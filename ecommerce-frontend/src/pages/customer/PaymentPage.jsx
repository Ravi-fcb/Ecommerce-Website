import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { CreditCard, ShieldCheck, AlertCircle, RefreshCw, CheckCircle2 } from 'lucide-react';
import { ordersApi, paymentsApi } from '../../api/ordersApi';
import { useToast } from '../../context/ToastContext';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import { formatCurrency, getErrorMessage } from '../../utils/formatters';

export default function PaymentPage() {
  const { orderId } = useParams();
  const navigate = useNavigate();
  const toast = useToast();

  const [order, setOrder] = useState(null);
  const [loading, setLoading] = useState(true);
  const [processing, setProcessing] = useState(false);
  const [paymentError, setPaymentError] = useState('');
  const [mockSession, setMockSession] = useState(null);

  useEffect(() => {
    const loadOrder = async () => {
      try {
        const data = await ordersApi.getOrder(orderId);
        setOrder(data);
        if (data.paymentStatus === 'Paid') {
          navigate(`/order-confirmation/${data.id}`, { replace: true });
        }
      } catch (err) {
        toast.error(getErrorMessage(err));
        navigate('/orders');
      } finally {
        setLoading(false);
      }
    };
    loadOrder();
  }, [orderId, navigate, toast]);

  const handlePayNow = async () => {
    setProcessing(true);
    setPaymentError('');
    try {
      const session = await paymentsApi.createRazorpayOrder(order.id);

      if (session.isMockMode) {
        // Test simulation mode when Razorpay dashboard keys are not set in .env
        setMockSession(session);
        setProcessing(false);
        return;
      }

      if (!window.Razorpay) {
        throw new Error('Razorpay checkout script failed to load. Check your connection.');
      }

      const options = {
        key: session.keyId,
        amount: session.amountInSubunits,
        currency: session.currency,
        name: 'NexCart Commerce',
        description: `Order ${session.orderNumber}`,
        order_id: session.razorpayOrderId,
        prefill: {
          name: session.customerName,
          email: session.customerEmail,
          contact: session.customerPhone || ''
        },
        theme: { color: '#4f46e5' },
        handler: async (response) => {
          try {
            await paymentsApi.verifyPayment({
              orderId: order.id,
              razorpayOrderId: response.razorpay_order_id,
              razorpayPaymentId: response.razorpay_payment_id,
              razorpaySignature: response.razorpay_signature
            });
            toast.success('Payment verified! Order confirmed.');
            navigate(`/order-confirmation/${order.id}`, { replace: true });
          } catch (verifyErr) {
            const msg = getErrorMessage(verifyErr, 'Payment verification failed.');
            setPaymentError(msg);
            toast.error(msg);
          } finally {
            setProcessing(false);
          }
        },
        modal: {
          ondismiss: async () => {
            try {
              await paymentsApi.recordFailure({
                orderId: order.id,
                razorpayOrderId: session.razorpayOrderId,
                reason: 'Payment cancelled by customer in Razorpay modal'
              });
            } catch {
              // Ignore failure logging error if user dismissed quickly
            } finally {
              setPaymentError('Payment window was closed. You can retry anytime.');
              setProcessing(false);
            }
          }
        }
      };

      const rzp = new window.Razorpay(options);
      rzp.on('payment.failed', async (resp) => {
        const reason = resp?.error?.description || 'Payment declined at Razorpay';
        try {
          await paymentsApi.recordFailure({
            orderId: order.id,
            razorpayOrderId: session.razorpayOrderId,
            razorpayPaymentId: resp?.error?.metadata?.payment_id,
            reason
          });
        } catch {
          // Keep user-facing payment error even if logging fails
        } finally {
          setPaymentError(reason);
          toast.error(reason);
          setProcessing(false);
        }
      });
      rzp.open();
    } catch (err) {
      const msg = getErrorMessage(err);
      setPaymentError(msg);
      toast.error(msg);
      setProcessing(false);
    }
  };

  const handleMockSuccess = async () => {
    setProcessing(true);
    try {
      const mockPayload = await paymentsApi.mockComplete(mockSession.razorpayOrderId);
      await paymentsApi.verifyPayment({
        orderId: order.id,
        razorpayOrderId: mockPayload.razorpayOrderId,
        razorpayPaymentId: mockPayload.razorpayPaymentId,
        razorpaySignature: mockPayload.razorpaySignature
      });
      toast.success('Test payment verified via HMAC-SHA256! Order confirmed.');
      navigate(`/order-confirmation/${order.id}`, { replace: true });
    } catch (err) {
      setPaymentError(getErrorMessage(err));
      toast.error(getErrorMessage(err));
    } finally {
      setProcessing(false);
    }
  };

  const handleMockFailure = async () => {
    setProcessing(true);
    try {
      await paymentsApi.recordFailure({
        orderId: order.id,
        razorpayOrderId: mockSession.razorpayOrderId,
        reason: 'Simulated payment failure in Razorpay test mode'
      });
      setMockSession(null);
      setPaymentError('Payment failed (simulated). Click "Retry Payment" to try again.');
      toast.error('Payment failed. You can retry payment.');
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setProcessing(false);
    }
  };

  if (loading) return <LoadingSpinner fullScreen label="Loading payment details..." />;
  if (!order) return null;

  return (
    <div className="max-w-2xl mx-auto px-4 py-12">
      <div className="bg-white rounded-3xl border border-slate-200 shadow-xl p-8 space-y-6">
        <div className="flex items-center justify-between border-b border-slate-100 pb-5">
          <div>
            <p className="text-xs font-semibold uppercase tracking-wider text-brand-600">
              Secure Razorpay Checkout
            </p>
            <h1 className="text-2xl font-bold text-slate-900 mt-1">Order {order.orderNumber}</h1>
          </div>
          <div className="text-right">
            <div className="text-xs text-slate-500">Payable Amount</div>
            <div className="text-2xl font-extrabold text-slate-900">
              {formatCurrency(order.totalAmount)}
            </div>
          </div>
        </div>

        {paymentError && (
          <div className="p-4 rounded-2xl bg-rose-50 border border-rose-200 text-rose-800 text-sm flex items-start gap-3">
            <AlertCircle className="w-5 h-5 shrink-0 mt-0.5 text-rose-600" />
            <div>
              <div className="font-semibold">Payment Incomplete</div>
              <p className="mt-0.5">{paymentError}</p>
            </div>
          </div>
        )}

        <div className="bg-slate-50 rounded-2xl p-4 space-y-2 text-sm border border-slate-200/70">
          {order.items.map((item) => (
            <div key={item.id} className="flex justify-between text-slate-700">
              <span>
                {item.productName} × {item.Quantity ?? item.quantity}
              </span>
              <span className="font-semibold">{formatCurrency(item.lineTotal)}</span>
            </div>
          ))}
          <div className="border-t border-slate-200 pt-2 flex justify-between font-bold text-slate-900">
            <span>Total (incl. tax &amp; shipping)</span>
            <span>{formatCurrency(order.totalAmount)}</span>
          </div>
        </div>

        {mockSession ? (
          <div className="p-5 rounded-2xl border-2 border-brand-200 bg-brand-50/50 space-y-4">
            <div className="flex items-center gap-2 text-brand-800 font-semibold text-sm">
              <CreditCard className="w-4 h-4" />
              Razorpay Test Sandbox Simulator (Order: {mockSession.razorpayOrderId})
            </div>
            <p className="text-xs text-slate-600">
              Live Razorpay keys are not set in `.env`, so backend Test Simulation Mode is active. Both paths execute full backend HMAC-SHA256 signature verification and atomic inventory updates.
            </p>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <button
                onClick={handleMockSuccess}
                disabled={processing}
                className="inline-flex items-center justify-center gap-2 py-3 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white font-semibold text-sm"
              >
                <CheckCircle2 className="w-4 h-4" />
                Simulate Payment Success
              </button>
              <button
                onClick={handleMockFailure}
                disabled={processing}
                className="inline-flex items-center justify-center gap-2 py-3 rounded-xl bg-rose-600 hover:bg-rose-700 text-white font-semibold text-sm"
              >
                <AlertCircle className="w-4 h-4" />
                Simulate Payment Failure
              </button>
            </div>
          </div>
        ) : (
          <button
            onClick={handlePayNow}
            disabled={processing}
            className="w-full inline-flex items-center justify-center gap-2 py-4 rounded-xl bg-brand-600 hover:bg-brand-700 text-white font-semibold text-base shadow-lg shadow-brand-500/20 transition-colors disabled:opacity-50"
          >
            {paymentError ? <RefreshCw className="w-5 h-5" /> : <CreditCard className="w-5 h-5" />}
            {processing
              ? 'Initializing Razorpay...'
              : paymentError
              ? `Retry Payment (${formatCurrency(order.totalAmount)})`
              : `Pay ${formatCurrency(order.totalAmount)} with Razorpay`}
          </button>
        )}

        <div className="flex items-center justify-center gap-2 text-xs text-slate-500">
          <ShieldCheck className="w-4 h-4 text-emerald-600" />
          256-bit encrypted • Razorpay Test Mode • Signature verified on server
        </div>
      </div>
    </div>
  );
}

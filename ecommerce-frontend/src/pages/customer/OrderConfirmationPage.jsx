import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { CheckCircle2, Package, ArrowRight, AlertCircle } from 'lucide-react';
import { ordersApi } from '../../api/ordersApi';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import { formatCurrency, formatDateTime, getErrorMessage } from '../../utils/formatters';

export default function OrderConfirmationPage() {
  const { orderId } = useParams();
  const [order, setOrder] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    let active = true;
    ordersApi
      .getOrder(orderId)
      .then((res) => {
        if (active) setOrder(res);
      })
      .catch((err) => {
        if (active) setError(getErrorMessage(err, 'Could not load order confirmation.'));
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [orderId]);

  if (loading) return <LoadingSpinner fullScreen label="Loading confirmation..." />;

  if (error || !order) {
    return (
      <div className="max-w-xl mx-auto px-4 py-12 text-center space-y-4">
        <AlertCircle className="w-10 h-10 text-rose-500 mx-auto" />
        <p className="text-slate-700 text-sm">{error || 'Order not found.'}</p>
        <Link
          to="/orders"
          className="inline-flex px-5 py-2.5 rounded-xl bg-brand-600 text-white text-sm font-semibold"
        >
          View My Orders
        </Link>
      </div>
    );
  }

  const isPaid = order.paymentStatus === 'Paid' || order.paymentStatus === 'PartialRefund';

  if (!isPaid) {
    return (
      <div className="max-w-2xl mx-auto px-4 py-12">
        <div className="bg-white rounded-3xl border border-amber-200 shadow-xl p-8 text-center space-y-5">
          <div className="w-14 h-14 rounded-full bg-amber-100 text-amber-600 flex items-center justify-center mx-auto">
            <AlertCircle className="w-8 h-8" />
          </div>
          <h1 className="text-2xl font-bold text-slate-900">Payment Not Completed</h1>
          <p className="text-sm text-slate-600">
            Order <span className="font-semibold text-slate-900">{order.orderNumber}</span> currently has payment status{' '}
            <span className="font-semibold">{order.paymentStatus}</span>.
          </p>
          <div className="flex justify-center gap-3">
            {order.status !== 'Cancelled' && order.status !== 'Refunded' && (
              <Link
                to={`/payment/${order.id}`}
                className="px-6 py-3 rounded-xl bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold"
              >
                Complete Payment
              </Link>
            )}
            <Link
              to="/orders"
              className="px-6 py-3 rounded-xl border border-slate-200 text-slate-700 text-sm font-semibold hover:bg-slate-50"
            >
              My Orders
            </Link>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="max-w-3xl mx-auto px-4 py-12">
      <div className="bg-white rounded-3xl border border-slate-200 shadow-xl p-8 text-center space-y-6">
        <div className="w-16 h-16 rounded-full bg-emerald-100 text-emerald-600 flex items-center justify-center mx-auto">
          <CheckCircle2 className="w-9 h-9" />
        </div>

        <div>
          <h1 className="text-3xl font-extrabold text-slate-900">Order Confirmed!</h1>
          <p className="text-slate-600 mt-2">
            Thank you for your purchase. Your order{' '}
            <span className="font-bold text-slate-900">{order.orderNumber}</span> has been confirmed.
          </p>
          <p className="text-xs text-slate-400 mt-1">{formatDateTime(order.createdAt)}</p>
        </div>

        <div className="bg-slate-50 rounded-2xl p-5 text-left space-y-3 border border-slate-200/70">
          <div className="flex justify-between text-sm">
            <span className="text-slate-500">Order Status</span>
            <span className="font-semibold text-brand-700">{order.status}</span>
          </div>
          <div className="flex justify-between text-sm">
            <span className="text-slate-500">Payment Status</span>
            <span className="font-semibold text-emerald-700">{order.paymentStatus}</span>
          </div>
          <div className="flex justify-between text-sm">
            <span className="text-slate-500">Shipping To</span>
            <span className="font-medium text-slate-800 text-right">
              {order.shippingAddress?.fullName}, {order.shippingAddress?.city}
            </span>
          </div>
          <div className="border-t border-slate-200 pt-3 flex justify-between font-bold text-slate-900">
            <span>Total Paid</span>
            <span>{formatCurrency(order.totalAmount)}</span>
          </div>
        </div>

        <div className="flex flex-wrap justify-center gap-4 pt-2">
          <Link
            to={`/orders/track/${order.orderNumber}`}
            className="inline-flex items-center gap-2 px-6 py-3 rounded-xl bg-brand-600 hover:bg-brand-700 text-white font-semibold text-sm"
          >
            <Package className="w-4 h-4" />
            Track Order
          </Link>
          <Link
            to="/products"
            className="inline-flex items-center gap-2 px-6 py-3 rounded-xl border border-slate-200 text-slate-700 font-semibold text-sm hover:bg-slate-50"
          >
            Continue Shopping
            <ArrowRight className="w-4 h-4" />
          </Link>
        </div>
      </div>
    </div>
  );
}

import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Package, CreditCard, XCircle, MapPin, AlertCircle } from 'lucide-react';
import { ordersApi } from '../../api/ordersApi';
import { useToast } from '../../context/ToastContext';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import EmptyState from '../../components/common/EmptyState';
import Pagination from '../../components/common/Pagination';
import ConfirmDialog from '../../components/common/ConfirmDialog';
import { ORDER_STATUS_COLORS, PAYMENT_STATUS_COLORS } from '../../utils/constants';
import { formatCurrency, formatDateTime, getErrorMessage, resolveMediaUrl } from '../../utils/formatters';

export default function MyOrdersPage() {
  const [data, setData] = useState({ items: [], page: 1, totalPages: 0 });
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [cancelTarget, setCancelTarget] = useState(null);
  const [cancelling, setCancelling] = useState(false);
  const toast = useToast();

  const loadOrders = async (p = page) => {
    setLoading(true);
    setError('');
    try {
      const res = await ordersApi.getMyOrders({ page: p, pageSize: 8 });
      setData(res);
    } catch (err) {
      const msg = getErrorMessage(err, 'Unable to load your orders.');
      setError(msg);
      toast.error(msg);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadOrders(page);
  }, [page]);

  const handleCancelOrder = async () => {
    if (!cancelTarget || cancelling) return;
    setCancelling(true);
    try {
      const idempotencyKey =
        typeof crypto !== 'undefined' && crypto.randomUUID
          ? `cancel-${cancelTarget.id}-${crypto.randomUUID()}`
          : `cancel-${cancelTarget.id}-${Date.now()}`;
      await ordersApi.cancelOrder(
        cancelTarget.id,
        'Cancelled by customer from My Orders',
        idempotencyKey
      );
      toast.success(`Order ${cancelTarget.orderNumber} cancelled.`);
      setCancelTarget(null);
      loadOrders(page);
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setCancelling(false);
    }
  };

  if (loading) return <LoadingSpinner fullScreen label="Loading your orders..." />;

  if (error && data.items.length === 0) {
    return (
      <div className="max-w-3xl mx-auto px-4 py-12">
        <div className="bg-rose-50 border border-rose-200 rounded-2xl p-6 text-center space-y-4">
          <AlertCircle className="w-8 h-8 text-rose-600 mx-auto" />
          <p className="text-sm font-medium text-rose-800">{error}</p>
          <button
            onClick={() => loadOrders(page)}
            className="px-5 py-2.5 rounded-xl bg-brand-600 text-white text-sm font-semibold hover:bg-brand-700"
          >
            Retry
          </button>
        </div>
      </div>
    );
  }

  if (data.items.length === 0) {
    return (
      <div className="max-w-7xl mx-auto px-4 py-12">
        <EmptyState
          icon={Package}
          title="No orders yet"
          description="Once you place an order, you can track shipping and manage returns here."
          action={
            <Link
              to="/products"
              className="px-6 py-3 rounded-xl bg-brand-600 text-white text-sm font-semibold hover:bg-brand-700"
            >
              Browse Products
            </Link>
          }
        />
      </div>
    );
  }

  return (
    <div className="max-w-5xl mx-auto px-4 sm:px-6 lg:px-8 py-10">
      <h1 className="text-3xl font-bold text-slate-900 mb-8">My Orders</h1>

      <div className="space-y-5">
        {data.items.map((order) => {
          const canCancel =
            ['PendingPayment', 'PaymentFailed', 'Confirmed', 'Processing'].includes(order.status) &&
            order.paymentStatus !== 'RefundPending';
          const needsPayment =
            ['Pending', 'Failed'].includes(order.paymentStatus) &&
            order.status !== 'Cancelled' &&
            order.status !== 'Refunded';

          return (
            <div
              key={order.id}
              className="bg-white rounded-2xl border border-slate-200 p-5 sm:p-6 shadow-sm space-y-4"
            >
              <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 pb-4">
                <div>
                  <div className="font-bold text-slate-900 text-base">{order.orderNumber}</div>
                  <div className="text-xs text-slate-500 mt-0.5">
                    Placed on {formatDateTime(order.createdAt)}
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2">
                  <span
                    className={`px-3 py-1 rounded-full text-xs font-semibold border ${
                      ORDER_STATUS_COLORS[order.status] || 'bg-slate-100 text-slate-700'
                    }`}
                  >
                    {order.status}
                  </span>
                  <span
                    className={`px-2.5 py-1 rounded-full text-xs font-semibold ${
                      PAYMENT_STATUS_COLORS[order.paymentStatus] || 'bg-slate-100 text-slate-700'
                    }`}
                  >
                    Payment: {order.paymentStatus}
                  </span>
                </div>
              </div>

              <div className="space-y-2.5">
                {order.items.map((item) => (
                  <div key={item.id} className="flex items-center justify-between gap-3 text-sm">
                    <div className="flex items-center gap-3 min-w-0">
                      <img
                        src={
                          resolveMediaUrl(item.productImageUrl) ||
                          'https://images.unsplash.com/photo-1523275335684-37898b6baf30?auto=format&fit=crop&w=200&q=80'
                        }
                        alt={item.productName}
                        className="w-12 h-12 rounded-lg object-cover bg-slate-100 shrink-0"
                      />
                      <div className="min-w-0">
                        <div className="font-medium text-slate-800 truncate">{item.productName}</div>
                        <div className="text-xs text-slate-500">
                          {formatCurrency(item.unitPrice)} × {item.quantity}
                        </div>
                      </div>
                    </div>
                    <div className="font-semibold text-slate-900">{formatCurrency(item.lineTotal)}</div>
                  </div>
                ))}
              </div>

              {Number(order.refundedAmount || 0) > 0 && (
                <div className="text-xs bg-teal-50 border border-teal-200 rounded-xl px-3.5 py-2 text-teal-800 flex flex-wrap justify-between gap-2">
                  <span>
                    Refunded: <strong>{formatCurrency(order.refundedAmount)}</strong> ({order.refundStatus})
                  </span>
                  {order.refunds?.[0]?.razorpayRefundId && (
                    <span className="font-mono">Refund ID: {order.refunds[0].razorpayRefundId}</span>
                  )}
                </div>
              )}

              <div className="flex flex-wrap items-center justify-between gap-4 border-t border-slate-100 pt-4">
                <div className="text-sm">
                  <span className="text-slate-500">Total: </span>
                  <span className="text-lg font-bold text-slate-900">
                    {formatCurrency(order.totalAmount)}
                  </span>
                </div>

                <div className="flex flex-wrap items-center gap-2.5">
                  <Link
                    to={`/orders/track/${order.orderNumber}`}
                    className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl border border-slate-200 text-xs font-semibold text-slate-700 hover:bg-slate-50"
                  >
                    <MapPin className="w-3.5 h-3.5" />
                    Track Order
                  </Link>

                  {needsPayment && (
                    <Link
                      to={`/payment/${order.id}`}
                      className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-brand-600 text-white text-xs font-semibold hover:bg-brand-700"
                    >
                      <CreditCard className="w-3.5 h-3.5" />
                      Complete / Retry Payment
                    </Link>
                  )}

                  {canCancel && (
                    <button
                      onClick={() => setCancelTarget(order)}
                      className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl border border-rose-200 text-rose-600 text-xs font-semibold hover:bg-rose-50"
                    >
                      <XCircle className="w-3.5 h-3.5" />
                      Cancel Order
                    </button>
                  )}
                </div>
              </div>
            </div>
          );
        })}
      </div>

      <Pagination page={data.page} totalPages={data.totalPages} onPageChange={setPage} />

      <ConfirmDialog
        open={Boolean(cancelTarget)}
        title="Cancel Order?"
        message={`Are you sure you want to cancel ${cancelTarget?.orderNumber}? ${
          cancelTarget?.paymentStatus === 'Paid' || cancelTarget?.paymentStatus === 'PartialRefund'
            ? 'A refund will be initiated via Razorpay before cancelling and restoring stock.'
            : 'This unpaid order will be cancelled immediately.'
        }`}
        confirmLabel="Yes, Cancel Order"
        danger
        loading={cancelling}
        onConfirm={handleCancelOrder}
        onCancel={() => setCancelTarget(null)}
      />
    </div>
  );
}

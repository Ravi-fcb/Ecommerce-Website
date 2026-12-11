import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { CheckCircle2, Truck, ArrowLeft, PackageCheck } from 'lucide-react';
import { ordersApi } from '../../api/ordersApi';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import { ORDER_TIMELINE_STEPS } from '../../utils/constants';
import { formatCurrency, formatDateTime, getErrorMessage } from '../../utils/formatters';

export default function OrderTrackingPage() {
  const { orderNumber } = useParams();
  const [order, setOrder] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    let active = true;
    ordersApi
      .trackOrder(orderNumber)
      .then((res) => {
        if (active) setOrder(res);
      })
      .catch((err) => {
        if (active) setError(getErrorMessage(err, 'Order not found.'));
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [orderNumber]);

  if (loading) return <LoadingSpinner fullScreen label="Tracking order..." />;
  if (error || !order) {
    return (
      <div className="max-w-3xl mx-auto px-4 py-12 text-center">
        <p className="text-slate-600">{error || 'Order not found.'}</p>
        <Link to="/orders" className="text-brand-600 font-semibold mt-3 inline-block">
          Back to My Orders
        </Link>
      </div>
    );
  }

  const activeIdx = ORDER_TIMELINE_STEPS.indexOf(order.status);

  return (
    <div className="max-w-4xl mx-auto px-4 py-10 space-y-6">
      <Link to="/orders" className="inline-flex items-center gap-1.5 text-sm text-slate-600 hover:text-brand-600">
        <ArrowLeft className="w-4 h-4" /> Back to My Orders
      </Link>

      <div className="bg-white rounded-3xl border border-slate-200 p-6 sm:p-8 shadow-sm space-y-8">
        <div className="flex flex-wrap items-center justify-between gap-4 border-b border-slate-100 pb-5">
          <div>
            <h1 className="text-2xl font-bold text-slate-900">{order.orderNumber}</h1>
            <p className="text-sm text-slate-500 mt-1">Placed {formatDateTime(order.createdAt)}</p>
          </div>
          <div className="text-right">
            <div className="text-xs text-slate-500">Current Status</div>
            <div className="text-lg font-bold text-brand-600">{order.status}</div>
          </div>
        </div>

        {/* Stepper */}
        {activeIdx >= 0 ? (
          <div className="grid grid-cols-4 gap-2">
            {ORDER_TIMELINE_STEPS.map((step, idx) => {
              const completed = idx <= activeIdx;
              return (
                <div key={step} className="flex flex-col items-center text-center gap-2">
                  <div
                    className={`w-10 h-10 rounded-full flex items-center justify-center font-bold text-sm ${
                      completed ? 'bg-emerald-600 text-white' : 'bg-slate-100 text-slate-400'
                    }`}
                  >
                    {idx === 2 ? (
                      <Truck className="w-5 h-5" />
                    ) : idx === 3 ? (
                      <PackageCheck className="w-5 h-5" />
                    ) : (
                      <CheckCircle2 className="w-5 h-5" />
                    )}
                  </div>
                  <span
                    className={`text-xs font-semibold ${
                      completed ? 'text-slate-900' : 'text-slate-400'
                    }`}
                  >
                    {step}
                  </span>
                </div>
              );
            })}
          </div>
        ) : (
          <div className="p-4 rounded-2xl bg-slate-50 border border-slate-200 text-sm text-slate-700">
            Order status: <strong>{order.status}</strong>
            {order.cancellationReason && ` — ${order.cancellationReason}`}
          </div>
        )}

        {order.trackingNumber && (
          <div className="p-4 rounded-2xl bg-brand-50 border border-brand-100 flex flex-wrap justify-between gap-2 text-sm">
            <span className="text-brand-900">
              Carrier: <strong>{order.Carrier || order.carrier || 'Standard Express'}</strong>
            </span>
            <span className="text-brand-900">
              Tracking ID: <strong>{order.trackingNumber}</strong>
            </span>
          </div>
        )}

        <div className="grid grid-cols-1 md:grid-cols-2 gap-6 pt-2">
          <div className="p-4 rounded-2xl bg-slate-50 border border-slate-200/70 space-y-1 text-sm">
            <h3 className="font-semibold text-slate-900 mb-2">Delivery Address</h3>
            <p className="font-medium text-slate-800">{order.shippingAddress?.fullName}</p>
            <p className="text-slate-600">{order.shippingAddress?.addressLine1}</p>
            <p className="text-slate-600">
              {order.shippingAddress?.city}, {order.shippingAddress?.state} -{' '}
              {order.shippingAddress?.postalCode}
            </p>
            <p className="text-slate-500 text-xs">Phone: {order.shippingAddress?.phone}</p>
          </div>

          <div className="p-4 rounded-2xl bg-slate-50 border border-slate-200/70 space-y-1.5 text-sm">
            <h3 className="font-semibold text-slate-900 mb-2">Payment Breakdown</h3>
            <div className="flex justify-between text-slate-600">
              <span>Subtotal</span>
              <span>{formatCurrency(order.subtotal)}</span>
            </div>
            {order.discountAmount > 0 && (
              <div className="flex justify-between text-emerald-600">
                <span>Discount</span>
                <span>-{formatCurrency(order.discountAmount)}</span>
              </div>
            )}
            <div className="flex justify-between text-slate-600">
              <span>Tax</span>
              <span>{formatCurrency(order.taxAmount)}</span>
            </div>
            <div className="flex justify-between font-bold text-slate-900 pt-1 border-t border-slate-200">
              <span>Total</span>
              <span>{formatCurrency(order.totalAmount)}</span>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}

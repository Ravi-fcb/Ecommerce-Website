import { useEffect, useState } from 'react';
import { Search, Truck, RotateCcw, AlertCircle } from 'lucide-react';
import { adminApi } from '../../api/adminApi';
import { useToast } from '../../context/ToastContext';
import Modal from '../../components/common/Modal';
import Pagination from '../../components/common/Pagination';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import {
  ORDER_STATUS_COLORS,
  PAYMENT_STATUS_COLORS,
  REFUND_STATUS_COLORS
} from '../../utils/constants';
import { formatCurrency, formatDateTime, getErrorMessage } from '../../utils/formatters';

const STATUS_OPTIONS = [
  'PendingPayment',
  'PaymentFailed',
  'Confirmed',
  'Processing',
  'Shipped',
  'Delivered',
  'Cancelled',
  'Refunded'
];

export default function AdminOrdersPage() {
  const [data, setData] = useState({ items: [], page: 1, totalPages: 0 });
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [selectedOrder, setSelectedOrder] = useState(null);
  const [updateForm, setUpdateForm] = useState({ status: '', trackingNumber: '', carrier: '' });
  const [refundForm, setRefundForm] = useState({
    amount: '',
    reason: 'Admin initiated refund',
    restockItems: false
  });
  const [savingStatus, setSavingStatus] = useState(false);
  const [refunding, setRefunding] = useState(false);
  const toast = useToast();

  const load = async () => {
    setLoading(true);
    setLoadError('');
    try {
      const res = await adminApi.getOrders({
        search: search || undefined,
        status: statusFilter || undefined,
        page,
        pageSize: 12
      });
      setData(res);
    } catch (err) {
      const msg = getErrorMessage(err, 'Failed to load orders.');
      setLoadError(msg);
      toast.error(msg);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, [page, statusFilter]);

  const openManage = (order) => {
    setSelectedOrder(order);
    setUpdateForm({
      status: order.status,
      trackingNumber: order.trackingNumber || '',
      carrier: order.carrier || ''
    });
    const remaining = Number(order.remainingRefundableAmount ?? 0);
    setRefundForm({
      amount: remaining > 0 ? String(remaining) : '',
      reason: 'Admin initiated refund',
      restockItems: false
    });
  };

  const handleUpdateStatus = async (e) => {
    e.preventDefault();
    if (!selectedOrder || savingStatus) return;
    setSavingStatus(true);
    try {
      await adminApi.updateOrderStatus(selectedOrder.id, updateForm);
      toast.success(`Order ${selectedOrder.orderNumber} updated to ${updateForm.status}`);
      setSelectedOrder(null);
      load();
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setSavingStatus(false);
    }
  };

  const handleRefund = async () => {
    if (!selectedOrder || refunding) return;
    const remaining = Number(selectedOrder.remainingRefundableAmount ?? 0);
    const parsedAmount = Number(refundForm.amount);

    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0 || parsedAmount > remaining) {
      toast.error(`Enter a valid refund amount between 0.01 and ${formatCurrency(remaining)}.`);
      return;
    }

    setRefunding(true);
    try {
      const idempotencyKey =
        typeof crypto !== 'undefined' && crypto.randomUUID
          ? `adm-${selectedOrder.id}-${crypto.randomUUID()}`
          : `adm-${selectedOrder.id}-${Date.now()}`;

      const updated = await adminApi.refundOrder(selectedOrder.id, {
        amount: parsedAmount,
        reason: refundForm.reason.trim() || 'Admin initiated refund',
        restockItems: Boolean(refundForm.restockItems),
        idempotencyKey
      });

      toast.success(`Refund of ${formatCurrency(parsedAmount)} processed for ${selectedOrder.orderNumber}`);
      openManage(updated);
      load();
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setRefunding(false);
    }
  };

  const canRefundSelected =
    selectedOrder &&
    (selectedOrder.paymentStatus === 'Paid' || selectedOrder.paymentStatus === 'PartialRefund') &&
    Number(selectedOrder.remainingRefundableAmount ?? 0) > 0;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-bold text-slate-900">Order &amp; Refund Management</h1>
        <div className="flex flex-wrap gap-3">
          <form
            onSubmit={(e) => {
              e.preventDefault();
              setPage(1);
              load();
            }}
            className="relative"
          >
            <Search className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
            <input
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder="Order #, customer..."
              className="pl-9 pr-4 py-2 rounded-xl border border-slate-200 bg-white text-sm"
            />
          </form>
          <select
            value={statusFilter}
            onChange={(e) => {
              setPage(1);
              setStatusFilter(e.target.value);
            }}
            className="px-3.5 py-2 rounded-xl border border-slate-200 bg-white text-sm"
          >
            <option value="">All Statuses</option>
            {STATUS_OPTIONS.map((s) => (
              <option key={s} value={s}>{s}</option>
            ))}
          </select>
        </div>
      </div>

      {loadError && (
        <div className="p-4 rounded-xl bg-rose-50 border border-rose-200 text-rose-800 text-sm flex items-center gap-2">
          <AlertCircle className="w-4 h-4 shrink-0" />
          <span>{loadError}</span>
        </div>
      )}

      {loading ? (
        <LoadingSpinner label="Loading orders..." />
      ) : (
        <div className="bg-white rounded-2xl border border-slate-200 shadow-sm overflow-x-auto">
          <table className="w-full text-sm text-left">
            <thead className="text-xs uppercase text-slate-500 bg-slate-50 border-b border-slate-200">
              <tr>
                <th className="py-3.5 px-4">Order #</th>
                <th className="py-3.5 px-4">Customer</th>
                <th className="py-3.5 px-4">Date</th>
                <th className="py-3.5 px-4">Order Status</th>
                <th className="py-3.5 px-4">Payment</th>
                <th className="py-3.5 px-4 text-right">Total</th>
                <th className="py-3.5 px-4 text-right">Action</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {data.items.map((o) => (
                <tr key={o.id} className="hover:bg-slate-50/70">
                  <td className="py-3 px-4 font-semibold text-slate-900">{o.orderNumber}</td>
                  <td className="py-3 px-4">
                    <div className="font-medium text-slate-900">{o.customerName}</div>
                    <div className="text-xs text-slate-500">{o.customerEmail}</div>
                  </td>
                  <td className="py-3 px-4 text-xs text-slate-500">{formatDateTime(o.createdAt)}</td>
                  <td className="py-3 px-4">
                    <span className={`px-2.5 py-1 rounded-full text-xs font-semibold border ${ORDER_STATUS_COLORS[o.status] || ''}`}>
                      {o.status}
                    </span>
                  </td>
                  <td className="py-3 px-4">
                    <div className="flex flex-col gap-1 items-start">
                      <span className={`px-2.5 py-1 rounded-full text-xs font-semibold ${PAYMENT_STATUS_COLORS[o.paymentStatus] || ''}`}>
                        {o.paymentStatus}
                      </span>
                      {Number(o.refundedAmount || 0) > 0 && (
                        <span className="text-[11px] text-slate-500">
                          Refunded: {formatCurrency(o.refundedAmount)}
                        </span>
                      )}
                    </div>
                  </td>
                  <td className="py-3 px-4 text-right font-bold text-slate-900">{formatCurrency(o.totalAmount)}</td>
                  <td className="py-3 px-4 text-right">
                    <button
                      onClick={() => openManage(o)}
                      className="px-3 py-1.5 rounded-lg bg-slate-900 hover:bg-brand-600 text-white text-xs font-semibold"
                    >
                      Manage
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <Pagination page={data.page} totalPages={data.totalPages} onPageChange={setPage} />

      <Modal
        open={Boolean(selectedOrder)}
        onClose={() => setSelectedOrder(null)}
        title={`Manage Order ${selectedOrder?.orderNumber}`}
        maxWidth="max-w-2xl"
      >
        {selectedOrder && (
          <div className="space-y-6">
            <form onSubmit={handleUpdateStatus} className="space-y-4">
              <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Order Status</label>
                  <select
                    value={updateForm.status}
                    onChange={(e) => setUpdateForm((f) => ({ ...f, status: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  >
                    {STATUS_OPTIONS.map((s) => (
                      <option key={s} value={s}>{s}</option>
                    ))}
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Carrier</label>
                  <input
                    value={updateForm.carrier}
                    onChange={(e) => setUpdateForm((f) => ({ ...f, carrier: e.target.value }))}
                    placeholder="e.g. BlueDart"
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Tracking Number</label>
                  <input
                    value={updateForm.trackingNumber}
                    onChange={(e) => setUpdateForm((f) => ({ ...f, trackingNumber: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
              </div>
              <div className="flex justify-end">
                <button
                  type="submit"
                  disabled={savingStatus}
                  className="inline-flex items-center gap-1.5 px-5 py-2 rounded-xl bg-brand-600 text-white text-sm font-semibold hover:bg-brand-700 disabled:opacity-50"
                >
                  <Truck className="w-4 h-4" />
                  {savingStatus ? 'Saving...' : 'Save Order Update'}
                </button>
              </div>
            </form>

            {/* Refund Management Section */}
            <div className="border-t border-slate-200 pt-5 space-y-4">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h3 className="text-sm font-bold text-slate-900">Refund Management</h3>
                <span
                  className={`px-2.5 py-1 rounded-full text-xs font-semibold ${
                    REFUND_STATUS_COLORS[selectedOrder.refundStatus] || 'bg-slate-100 text-slate-700'
                  }`}
                >
                  Refund Status: {selectedOrder.refundStatus || 'None'}
                </span>
              </div>

              <div className="grid grid-cols-3 gap-3 bg-slate-50 rounded-xl p-3.5 border border-slate-200 text-xs">
                <div>
                  <div className="text-slate-500">Original Paid</div>
                  <div className="text-sm font-bold text-slate-900 mt-0.5">
                    {formatCurrency(
                      selectedOrder.payments?.find((p) =>
                        ['Captured', 'PartialRefund', 'Refunded', 'RefundPending'].includes(p.status)
                      )?.originalAmount ?? 0
                    )}
                  </div>
                </div>
                <div>
                  <div className="text-slate-500">Previously Refunded</div>
                  <div className="text-sm font-bold text-orange-700 mt-0.5">
                    {formatCurrency(selectedOrder.refundedAmount ?? 0)}
                  </div>
                </div>
                <div>
                  <div className="text-slate-500">Remaining Refundable</div>
                  <div className="text-sm font-bold text-emerald-700 mt-0.5">
                    {formatCurrency(selectedOrder.remainingRefundableAmount ?? 0)}
                  </div>
                </div>
              </div>

              {selectedOrder.paymentStatus === 'RefundPending' && (
                <div className="p-3 rounded-xl bg-yellow-50 border border-yellow-200 text-xs text-yellow-800">
                  A refund request is currently pending gateway confirmation. Duplicate refund requests are locked until reconciliation completes.
                </div>
              )}

              {canRefundSelected && (
                <div className="p-4 rounded-xl border border-rose-200 bg-rose-50/40 space-y-3">
                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                    <div>
                      <label className="block text-xs font-semibold text-slate-700 mb-1">
                        Refund Amount (INR)
                      </label>
                      <input
                        type="number"
                        step="0.01"
                        min="0.01"
                        max={selectedOrder.remainingRefundableAmount}
                        value={refundForm.amount}
                        onChange={(e) => setRefundForm((f) => ({ ...f, amount: e.target.value }))}
                        className="w-full px-3 py-2 rounded-lg border border-slate-200 bg-white text-sm"
                      />
                    </div>
                    <div>
                      <label className="block text-xs font-semibold text-slate-700 mb-1">
                        Refund Reason
                      </label>
                      <input
                        value={refundForm.reason}
                        onChange={(e) => setRefundForm((f) => ({ ...f, reason: e.target.value }))}
                        placeholder="Reason for refund"
                        className="w-full px-3 py-2 rounded-lg border border-slate-200 bg-white text-sm"
                      />
                    </div>
                  </div>

                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <label className="flex items-center gap-2 text-xs text-slate-700">
                      <input
                        type="checkbox"
                        checked={refundForm.restockItems}
                        onChange={(e) => setRefundForm((f) => ({ ...f, restockItems: e.target.checked }))}
                      />
                      Restore order inventory stock (check only for full cancellation/return)
                    </label>
                    <button
                      type="button"
                      disabled={refunding}
                      onClick={handleRefund}
                      className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white text-xs font-semibold disabled:opacity-50"
                    >
                      <RotateCcw className="w-3.5 h-3.5" />
                      {refunding ? 'Processing Refund...' : 'Issue Refund'}
                    </button>
                  </div>
                </div>
              )}

              {/* Refund History */}
              <div>
                <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-500 mb-2">
                  Refund Transaction History
                </h4>
                {selectedOrder.refunds && selectedOrder.refunds.length > 0 ? (
                  <div className="border border-slate-200 rounded-xl overflow-hidden">
                    <table className="w-full text-xs text-left">
                      <thead className="bg-slate-50 text-slate-500 border-b border-slate-200">
                        <tr>
                          <th className="py-2 px-3">Date</th>
                          <th className="py-2 px-3">Razorpay Refund ID</th>
                          <th className="py-2 px-3">Amount</th>
                          <th className="py-2 px-3">Status</th>
                          <th className="py-2 px-3">Reason</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-slate-100">
                        {selectedOrder.refunds.map((rf) => (
                          <tr key={rf.id}>
                            <td className="py-2 px-3 text-slate-500">{formatDateTime(rf.createdAt)}</td>
                            <td className="py-2 px-3 font-mono text-slate-700">
                              {rf.razorpayRefundId || '—'}
                            </td>
                            <td className="py-2 px-3 font-semibold text-slate-900">
                              {formatCurrency(rf.amount)}
                            </td>
                            <td className="py-2 px-3">
                              <span
                                className={`px-2 py-0.5 rounded-full font-semibold ${
                                  rf.status === 'Processed'
                                    ? 'bg-emerald-50 text-emerald-700'
                                    : rf.status === 'Failed'
                                    ? 'bg-rose-50 text-rose-700'
                                    : 'bg-amber-50 text-amber-700'
                                }`}
                              >
                                {rf.status}
                              </span>
                            </td>
                            <td className="py-2 px-3 text-slate-600">
                              {rf.failureReason || rf.reason || '—'}
                              {rf.restocked && (
                                <span className="ml-1.5 text-[10px] bg-slate-100 px-1.5 py-0.5 rounded">
                                  Restocked
                                </span>
                              )}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                ) : (
                  <p className="text-xs text-slate-500">No refund transactions recorded for this order.</p>
                )}
              </div>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}

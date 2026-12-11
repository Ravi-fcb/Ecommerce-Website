export const ORDER_STATUS_COLORS = {
  PendingPayment: 'bg-amber-100 text-amber-800 border-amber-200',
  Confirmed: 'bg-blue-100 text-blue-800 border-blue-200',
  Processing: 'bg-indigo-100 text-indigo-800 border-indigo-200',
  Shipped: 'bg-purple-100 text-purple-800 border-purple-200',
  Delivered: 'bg-emerald-100 text-emerald-800 border-emerald-200',
  Cancelled: 'bg-slate-100 text-slate-700 border-slate-200',
  Refunded: 'bg-teal-100 text-teal-800 border-teal-200',
  PaymentFailed: 'bg-rose-100 text-rose-800 border-rose-200'
};

export const PAYMENT_STATUS_COLORS = {
  Pending: 'bg-amber-100 text-amber-800',
  Paid: 'bg-emerald-100 text-emerald-800',
  Failed: 'bg-rose-100 text-rose-800',
  PartialRefund: 'bg-orange-100 text-orange-800',
  RefundPending: 'bg-yellow-100 text-yellow-800',
  Refunded: 'bg-teal-100 text-teal-800'
};

export const REFUND_STATUS_COLORS = {
  None: 'bg-slate-100 text-slate-600',
  PartialRefund: 'bg-orange-100 text-orange-800',
  FullyRefunded: 'bg-teal-100 text-teal-800',
  RefundPending: 'bg-yellow-100 text-yellow-800'
};

export const ORDER_TIMELINE_STEPS = ['Confirmed', 'Processing', 'Shipped', 'Delivered'];

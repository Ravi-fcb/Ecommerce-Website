import { useEffect, useState } from 'react';
import { Plus, Trash2 } from 'lucide-react';
import { adminApi } from '../../api/adminApi';
import { useToast } from '../../context/ToastContext';
import Modal from '../../components/common/Modal';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import { formatCurrency, formatDate, getErrorMessage } from '../../utils/formatters';

export default function AdminCouponsPage() {
  const [coupons, setCoupons] = useState([]);
  const [loading, setLoading] = useState(true);
  const [modalOpen, setModalOpen] = useState(false);
  const [form, setForm] = useState({
    code: '',
    description: '',
    discountType: 'Percentage',
    discountValue: 10,
    minOrderAmount: 500,
    maxDiscountAmount: 1000,
    usageLimit: 100,
    expiresAt: new Date(Date.now() + 30 * 86400000).toISOString().slice(0, 10),
    isActive: true
  });
  const toast = useToast();

  const load = () => {
    setLoading(true);
    adminApi
      .getCoupons()
      .then(setCoupons)
      .catch((err) => toast.error(getErrorMessage(err, 'Failed to load coupons.')))
      .finally(() => setLoading(false));
  };

  useEffect(() => {
    load();
  }, []);

  const handleSubmit = async (e) => {
    e.preventDefault();
    try {
      await adminApi.createCoupon({
        ...form,
        discountValue: Number(form.discountValue),
        minOrderAmount: Number(form.minOrderAmount),
        maxDiscountAmount: form.maxDiscountAmount ? Number(form.maxDiscountAmount) : null,
        usageLimit: form.usageLimit ? Number(form.usageLimit) : null,
        startsAt: new Date().toISOString(),
        expiresAt: new Date(form.expiresAt).toISOString()
      });
      toast.success('Coupon created');
      setModalOpen(false);
      load();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  const handleDelete = async (id) => {
    try {
      await adminApi.deleteCoupon(id);
      toast.success('Coupon deleted');
      load();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  if (loading) return <LoadingSpinner label="Loading coupons..." />;

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold text-slate-900">Discounts &amp; Coupons</h1>
        <button
          onClick={() => setModalOpen(true)}
          className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl bg-brand-600 text-white text-sm font-semibold"
        >
          <Plus className="w-4 h-4" /> Create Coupon
        </button>
      </div>

      <div className="bg-white rounded-2xl border border-slate-200 shadow-sm overflow-x-auto">
        <table className="w-full text-sm text-left">
          <thead className="text-xs uppercase text-slate-500 bg-slate-50 border-b border-slate-200">
            <tr>
              <th className="py-3.5 px-4">Code</th>
              <th className="py-3.5 px-4">Discount</th>
              <th className="py-3.5 px-4">Min Order</th>
              <th className="py-3.5 px-4">Usage</th>
              <th className="py-3.5 px-4">Expires</th>
              <th className="py-3.5 px-4 text-right">Action</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {coupons.map((c) => (
              <tr key={c.id}>
                <td className="py-3 px-4">
                  <span className="font-mono font-bold text-brand-700 bg-brand-50 px-2.5 py-1 rounded-lg">
                    {c.code}
                  </span>
                </td>
                <td className="py-3 px-4 font-semibold">
                  {c.discountType === 'Percentage' ? `${c.discountValue}%` : formatCurrency(c.discountValue)}
                </td>
                <td className="py-3 px-4">{formatCurrency(c.minOrderAmount)}</td>
                <td className="py-3 px-4 text-slate-600">
                  {c.usedCount} / {c.usageLimit ?? '∞'}
                </td>
                <td className="py-3 px-4 text-xs text-slate-500">{formatDate(c.expiresAt)}</td>
                <td className="py-3 px-4 text-right">
                  <button onClick={() => handleDelete(c.id)} className="p-1.5 text-slate-400 hover:text-rose-600">
                    <Trash2 className="w-4 h-4" />
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <Modal open={modalOpen} onClose={() => setModalOpen(false)} title="Create Discount Coupon" maxWidth="max-w-lg">
        <form onSubmit={handleSubmit} className="grid grid-cols-2 gap-4">
          <input required placeholder="Code (e.g. SAVE20)" value={form.code} onChange={(e) => setForm((f) => ({ ...f, code: e.target.value.toUpperCase() }))} className="col-span-2 px-3.5 py-2 rounded-xl border border-slate-200 text-sm uppercase" />
          <input placeholder="Description" value={form.description} onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))} className="col-span-2 px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
          <select value={form.discountType} onChange={(e) => setForm((f) => ({ ...f, discountType: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm">
            <option value="Percentage">Percentage (%)</option>
            <option value="FixedAmount">Fixed Amount (INR)</option>
          </select>
          <input type="number" required placeholder="Discount Value" value={form.discountValue} onChange={(e) => setForm((f) => ({ ...f, discountValue: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
          <input type="number" placeholder="Min Order Amount" value={form.minOrderAmount} onChange={(e) => setForm((f) => ({ ...f, minOrderAmount: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
          <input type="number" placeholder="Max Discount Cap" value={form.maxDiscountAmount} onChange={(e) => setForm((f) => ({ ...f, maxDiscountAmount: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
          <input type="number" placeholder="Usage Limit" value={form.usageLimit} onChange={(e) => setForm((f) => ({ ...f, usageLimit: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
          <input type="date" required value={form.expiresAt} onChange={(e) => setForm((f) => ({ ...f, expiresAt: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
          <div className="col-span-2 flex justify-end gap-2 pt-2">
            <button type="button" onClick={() => setModalOpen(false)} className="px-4 py-2 rounded-xl border border-slate-200 text-sm">Cancel</button>
            <button type="submit" className="px-5 py-2 rounded-xl bg-brand-600 text-white text-sm font-semibold">Create</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}

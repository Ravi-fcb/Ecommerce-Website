import { useEffect, useState } from 'react';
import { Plus, Pencil, Trash2 } from 'lucide-react';
import { adminApi } from '../../api/adminApi';
import { useToast } from '../../context/ToastContext';
import Modal from '../../components/common/Modal';
import ConfirmDialog from '../../components/common/ConfirmDialog';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import { getErrorMessage, resolveMediaUrl } from '../../utils/formatters';

export default function AdminCategoriesPage() {
  const [categories, setCategories] = useState([]);
  const [loading, setLoading] = useState(true);
  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [deleteTarget, setDeleteTarget] = useState(null);
  const [form, setForm] = useState({ name: '', description: '', imageUrl: '', displayOrder: 0, isActive: true });
  const toast = useToast();

  const load = () => {
    setLoading(true);
    adminApi
      .getCategories()
      .then(setCategories)
      .catch((err) => toast.error(getErrorMessage(err, 'Failed to load categories.')))
      .finally(() => setLoading(false));
  };

  useEffect(() => {
    load();
  }, []);

  const openModal = (cat = null) => {
    setEditing(cat);
    setForm(
      cat
        ? { name: cat.name, description: cat.description || '', imageUrl: cat.imageUrl || '', displayOrder: cat.displayOrder, isActive: cat.isActive }
        : { name: '', description: '', imageUrl: '', displayOrder: categories.length + 1, isActive: true }
    );
    setModalOpen(true);
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    try {
      const payload = { ...form, displayOrder: Number(form.displayOrder) };
      if (editing) {
        await adminApi.updateCategory(editing.id, payload);
        toast.success('Category updated');
      } else {
        await adminApi.createCategory(payload);
        toast.success('Category created');
      }
      setModalOpen(false);
      load();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  const handleDelete = async () => {
    try {
      await adminApi.deleteCategory(deleteTarget.id);
      toast.success('Category deleted');
      setDeleteTarget(null);
      load();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  if (loading) return <LoadingSpinner label="Loading categories..." />;

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold text-slate-900">Category Management</h1>
        <button onClick={() => openModal()} className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl bg-brand-600 text-white text-sm font-semibold">
          <Plus className="w-4 h-4" /> Add Category
        </button>
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
        {categories.map((cat) => (
          <div key={cat.id} className="bg-white rounded-2xl border border-slate-200 p-5 shadow-sm flex flex-col justify-between gap-4">
            <div className="flex items-start gap-4">
              <img
                src={resolveMediaUrl(cat.imageUrl) || 'https://images.unsplash.com/photo-1498049794561-7780e7231661?auto=format&fit=crop&w=200&q=80'}
                alt=""
                className="w-16 h-16 rounded-xl object-cover bg-slate-100 shrink-0"
              />
              <div>
                <h3 className="font-bold text-slate-900">{cat.name}</h3>
                <p className="text-xs text-slate-500 mt-0.5">{cat.productCount} active products</p>
                <p className="text-xs text-slate-600 mt-1 line-clamp-2">{cat.description}</p>
              </div>
            </div>
            <div className="flex items-center justify-between pt-3 border-t border-slate-100">
              <span className={`text-xs font-semibold px-2.5 py-0.5 rounded-full ${cat.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-slate-100 text-slate-500'}`}>
                {cat.isActive ? 'Active' : 'Hidden'}
              </span>
              <div className="flex gap-2">
                <button onClick={() => openModal(cat)} className="p-1.5 text-slate-500 hover:text-brand-600"><Pencil className="w-4 h-4" /></button>
                <button onClick={() => setDeleteTarget(cat)} className="p-1.5 text-slate-500 hover:text-rose-600"><Trash2 className="w-4 h-4" /></button>
              </div>
            </div>
          </div>
        ))}
      </div>

      <Modal open={modalOpen} onClose={() => setModalOpen(false)} title={editing ? 'Edit Category' : 'New Category'} maxWidth="max-w-lg">
        <form onSubmit={handleSubmit} className="space-y-4">
          <input required placeholder="Category Name" value={form.name} onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))} className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
          <textarea rows={2} placeholder="Description" value={form.description} onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))} className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
          <input placeholder="Image URL" value={form.imageUrl} onChange={(e) => setForm((f) => ({ ...f, imageUrl: e.target.value }))} className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
          <div className="flex items-center justify-between gap-4">
            <input type="number" placeholder="Order" value={form.displayOrder} onChange={(e) => setForm((f) => ({ ...f, displayOrder: e.target.value }))} className="w-28 px-3.5 py-2 rounded-xl border border-slate-200 text-sm" />
            <label className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={form.isActive} onChange={(e) => setForm((f) => ({ ...f, isActive: e.target.checked }))} />
              Active
            </label>
          </div>
          <div className="flex justify-end gap-2">
            <button type="button" onClick={() => setModalOpen(false)} className="px-4 py-2 rounded-xl border border-slate-200 text-sm">Cancel</button>
            <button type="submit" className="px-5 py-2 rounded-xl bg-brand-600 text-white text-sm font-semibold">Save</button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        title="Delete Category?"
        message={`Delete "${deleteTarget?.name}"? Categories containing products cannot be deleted.`}
        confirmLabel="Delete"
        danger
        onConfirm={handleDelete}
        onCancel={() => setDeleteTarget(null)}
      />
    </div>
  );
}

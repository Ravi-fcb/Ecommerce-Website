import { useEffect, useState } from 'react';
import { AlertTriangle, Save } from 'lucide-react';
import { adminApi } from '../../api/adminApi';
import { useToast } from '../../context/ToastContext';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import Pagination from '../../components/common/Pagination';
import { getErrorMessage } from '../../utils/formatters';

export default function AdminInventoryPage() {
  const [data, setData] = useState({ items: [], page: 1, totalPages: 0 });
  const [lowStock, setLowStock] = useState([]);
  const [edits, setEdits] = useState({});
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const toast = useToast();

  const load = async () => {
    setLoading(true);
    try {
      const [inv, low] = await Promise.all([
        adminApi.getInventory({ page, pageSize: 12 }),
        adminApi.getLowStock()
      ]);
      setData(inv);
      setLowStock(low);
    } catch (err) {
      toast.error(getErrorMessage(err, 'Failed to load inventory.'));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, [page]);

  const handleSaveStock = async (product) => {
    const val = edits[product.id];
    if (val === undefined) return;
    try {
      await adminApi.updateStock(product.id, {
        stockQuantity: Number(val.stockQuantity ?? product.stockQuantity),
        lowStockThreshold: Number(val.lowStockThreshold ?? product.lowStockThreshold)
      });
      toast.success(`Updated stock for ${product.sku}`);
      load();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  if (loading) return <LoadingSpinner label="Loading inventory..." />;

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-bold text-slate-900">Inventory &amp; Stock Control</h1>

      {lowStock.length > 0 && (
        <div className="bg-amber-50 border border-amber-200 rounded-2xl p-4 flex items-start gap-3">
          <AlertTriangle className="w-5 h-5 text-amber-600 shrink-0 mt-0.5" />
          <div className="text-sm text-amber-900">
            <strong>{lowStock.length} product(s)</strong> are at or below their low-stock threshold:{' '}
            {lowStock.map((p) => `${p.name} (${p.stockQuantity})`).join(', ')}
          </div>
        </div>
      )}

      <div className="bg-white rounded-2xl border border-slate-200 shadow-sm overflow-x-auto">
        <table className="w-full text-sm text-left">
          <thead className="text-xs uppercase text-slate-500 bg-slate-50 border-b border-slate-200">
            <tr>
              <th className="py-3.5 px-4">Product</th>
              <th className="py-3.5 px-4">SKU</th>
              <th className="py-3.5 px-4">Current Stock</th>
              <th className="py-3.5 px-4">Alert Threshold</th>
              <th className="py-3.5 px-4">Sold</th>
              <th className="py-3.5 px-4 text-right">Update</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {data.items.map((p) => {
              const edit = edits[p.id] || {};
              return (
                <tr key={p.id}>
                  <td className="py-3 px-4 font-semibold text-slate-900">{p.name}</td>
                  <td className="py-3 px-4 font-mono text-xs text-slate-500">{p.sku}</td>
                  <td className="py-3 px-4">
                    <input
                      type="number"
                      min="0"
                      value={edit.stockQuantity ?? p.stockQuantity}
                      onChange={(e) =>
                        setEdits((prev) => ({
                          ...prev,
                          [p.id]: { ...prev[p.id], stockQuantity: e.target.value }
                        }))
                      }
                      className="w-24 px-2.5 py-1.5 rounded-lg border border-slate-200 text-sm"
                    />
                  </td>
                  <td className="py-3 px-4">
                    <input
                      type="number"
                      min="0"
                      value={edit.lowStockThreshold ?? p.lowStockThreshold}
                      onChange={(e) =>
                        setEdits((prev) => ({
                          ...prev,
                          [p.id]: { ...prev[p.id], lowStockThreshold: e.target.value }
                        }))
                      }
                      className="w-24 px-2.5 py-1.5 rounded-lg border border-slate-200 text-sm"
                    />
                  </td>
                  <td className="py-3 px-4 text-slate-600">{p.soldCount}</td>
                  <td className="py-3 px-4 text-right">
                    <button
                      onClick={() => handleSaveStock(p)}
                      className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-slate-900 hover:bg-brand-600 text-white text-xs font-semibold"
                    >
                      <Save className="w-3.5 h-3.5" /> Save
                    </button>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      <Pagination page={data.page} totalPages={data.totalPages} onPageChange={setPage} />
    </div>
  );
}

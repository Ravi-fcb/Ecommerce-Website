import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  IndianRupee,
  ShoppingCart,
  Users,
  Package,
  AlertTriangle,
  TrendingUp
} from 'lucide-react';
import {
  ResponsiveContainer,
  AreaChart,
  Area,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  BarChart,
  Bar
} from 'recharts';
import { adminApi } from '../../api/adminApi';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import { ORDER_STATUS_COLORS } from '../../utils/constants';
import { formatCurrency, formatDate, getErrorMessage, resolveMediaUrl } from '../../utils/formatters';

export default function AdminDashboardPage() {
  const [data, setData] = useState(null);
  const [report, setReport] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    let active = true;
    Promise.all([adminApi.getAnalytics(), adminApi.getSalesReport({})])
      .then(([analytics, salesRep]) => {
        if (active) {
          setData(analytics);
          setReport(salesRep);
        }
      })
      .catch((err) => {
        if (active) setError(getErrorMessage(err, 'Failed to load dashboard analytics.'));
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  if (loading) return <LoadingSpinner fullScreen label="Loading analytics dashboard..." />;
  if (error || !data) {
    return (
      <div className="p-6 rounded-2xl bg-rose-50 border border-rose-200 text-rose-800 text-sm">
        {error || 'Analytics data unavailable.'}
      </div>
    );
  }

  const stats = [
    {
      label: 'Total Revenue',
      value: formatCurrency(data.totalRevenue),
      sub: `Avg order ${formatCurrency(data.averageOrderValue)}`,
      icon: IndianRupee,
      color: 'bg-emerald-50 text-emerald-600'
    },
    {
      label: 'Total Orders',
      value: data.totalOrders,
      sub: `${data.pendingOrdersCount} awaiting fulfillment`,
      icon: ShoppingCart,
      color: 'bg-brand-50 text-brand-600'
    },
    {
      label: 'Total Customers',
      value: data.totalCustomers,
      sub: 'Registered accounts',
      icon: Users,
      color: 'bg-indigo-50 text-indigo-600'
    },
    {
      label: 'Active Products',
      value: data.totalProducts,
      sub: `${data.lowStockCount} low-stock alerts`,
      icon: Package,
      color: 'bg-amber-50 text-amber-600'
    }
  ];

  return (
    <div className="space-y-8">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl sm:text-3xl font-bold text-slate-900">Executive Dashboard</h1>
          <p className="text-sm text-slate-500 mt-1">
            Real-time revenue, order throughput, and inventory health
          </p>
        </div>
        {report && (
          <div className="flex items-center gap-2 bg-white px-4 py-2 rounded-xl border border-slate-200 text-xs font-medium text-slate-600 shadow-sm">
            <TrendingUp className="w-4 h-4 text-emerald-600" />
            30-Day Gross: <strong className="text-slate-900">{formatCurrency(report.grossRevenue)}</strong>
            <span>• Tax: {formatCurrency(report.totalTax)}</span>
          </div>
        )}
      </div>

      {/* KPI Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-5">
        {stats.map((stat) => {
          const Icon = stat.icon;
          return (
            <div
              key={stat.label}
              className="bg-white rounded-2xl border border-slate-200 p-5 shadow-sm flex items-start justify-between"
            >
              <div>
                <p className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                  {stat.label}
                </p>
                <p className="text-2xl font-extrabold text-slate-900 mt-2">{stat.value}</p>
                <p className="text-xs text-slate-500 mt-1">{stat.sub}</p>
              </div>
              <div className={`w-11 h-11 rounded-xl flex items-center justify-center ${stat.color}`}>
                <Icon className="w-5 h-5" />
              </div>
            </div>
          );
        })}
      </div>

      {/* Charts */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
          <h2 className="text-base font-bold text-slate-900 mb-4">Monthly Sales Revenue (INR)</h2>
          <div className="h-72">
            <ResponsiveContainer width="100%" height="100%">
              <AreaChart data={data.monthlySales}>
                <defs>
                  <linearGradient id="revGrad" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="5%" stopColor="#4f46e5" stopOpacity={0.3} />
                    <stop offset="95%" stopColor="#4f46e5" stopOpacity={0} />
                  </linearGradient>
                </defs>
                <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" />
                <XAxis dataKey="month" tick={{ fontSize: 12 }} />
                <YAxis tick={{ fontSize: 12 }} />
                <Tooltip formatter={(val) => formatCurrency(val)} />
                <Area
                  type="monotone"
                  dataKey="revenue"
                  stroke="#4f46e5"
                  strokeWidth={2.5}
                  fillOpacity={1}
                  fill="url(#revGrad)"
                />
              </AreaChart>
            </ResponsiveContainer>
          </div>
        </div>

        <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
          <h2 className="text-base font-bold text-slate-900 mb-4">Revenue by Category</h2>
          <div className="h-72">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={data.categoryRevenue}>
                <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" />
                <XAxis dataKey="categoryName" tick={{ fontSize: 11 }} />
                <YAxis tick={{ fontSize: 12 }} />
                <Tooltip formatter={(val) => formatCurrency(val)} />
                <Bar dataKey="revenue" fill="#6366f1" radius={[8, 8, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </div>
      </div>

      {/* Top Selling & Low Stock Alerts */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
          <h2 className="text-base font-bold text-slate-900 mb-4">Top-Selling Products</h2>
          <div className="space-y-3">
            {data.topSellingProducts.map((p) => (
              <div
                key={p.productId}
                className="flex items-center justify-between gap-3 p-3 rounded-xl bg-slate-50 border border-slate-100"
              >
                <div className="flex items-center gap-3 min-w-0">
                  <img
                    src={resolveMediaUrl(p.imageUrl) || 'https://images.unsplash.com/photo-1523275335684-37898b6baf30?auto=format&fit=crop&w=150&q=80'}
                    alt=""
                    className="w-11 h-11 rounded-lg object-cover shrink-0"
                  />
                  <div className="min-w-0">
                    <div className="font-semibold text-sm text-slate-900 truncate">{p.name}</div>
                    <div className="text-xs text-slate-500">
                      {p.unitsSold} units sold • {p.stockQuantity} in stock
                    </div>
                  </div>
                </div>
                <div className="font-bold text-sm text-slate-900 shrink-0">
                  {formatCurrency(p.revenue)}
                </div>
              </div>
            ))}
          </div>
        </div>

        <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
          <div className="flex items-center justify-between mb-4">
            <h2 className="text-base font-bold text-slate-900 flex items-center gap-2">
              <AlertTriangle className="w-4 h-4 text-amber-500" />
              Low-Stock Alerts
            </h2>
            <Link to="/admin/inventory" className="text-xs font-semibold text-brand-600 hover:underline">
              Manage Stock
            </Link>
          </div>
          {data.lowStockProducts.length === 0 ? (
            <p className="text-sm text-slate-500 py-8 text-center">All products are well stocked.</p>
          ) : (
            <div className="space-y-2.5">
              {data.lowStockProducts.map((p) => (
                <div
                  key={p.id}
                  className="flex items-center justify-between p-3 rounded-xl bg-amber-50/60 border border-amber-200/70"
                >
                  <div>
                    <div className="font-semibold text-sm text-slate-900">{p.name}</div>
                    <div className="text-xs text-slate-500">SKU: {p.sku}</div>
                  </div>
                  <span className="px-2.5 py-1 rounded-full bg-rose-100 text-rose-800 text-xs font-bold">
                    {p.stockQuantity} left
                  </span>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>

      {/* Recent Orders */}
      <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm overflow-x-auto">
        <div className="flex items-center justify-between mb-4">
          <h2 className="text-base font-bold text-slate-900">Recent Orders</h2>
          <Link to="/admin/orders" className="text-xs font-semibold text-brand-600 hover:underline">
            View All Orders
          </Link>
        </div>
        <table className="w-full text-sm text-left">
          <thead className="text-xs uppercase text-slate-500 border-b border-slate-200">
            <tr>
              <th className="py-3 pr-4">Order #</th>
              <th className="py-3 pr-4">Customer</th>
              <th className="py-3 pr-4">Date</th>
              <th className="py-3 pr-4">Status</th>
              <th className="py-3 text-right">Amount</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {data.recentOrders.map((o) => (
              <tr key={o.id}>
                <td className="py-3 pr-4 font-semibold text-slate-900">{o.orderNumber}</td>
                <td className="py-3 pr-4 text-slate-600">{o.customerName}</td>
                <td className="py-3 pr-4 text-slate-500">{formatDate(o.createdAt)}</td>
                <td className="py-3 pr-4">
                  <span
                    className={`px-2.5 py-1 rounded-full text-xs font-semibold border ${
                      ORDER_STATUS_COLORS[o.status] || 'bg-slate-100'
                    }`}
                  >
                    {o.status}
                  </span>
                </td>
                <td className="py-3 text-right font-semibold text-slate-900">
                  {formatCurrency(o.totalAmount)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

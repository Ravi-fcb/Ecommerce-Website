import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Trash2, Minus, Plus, ShoppingBag, Tag, ArrowRight } from 'lucide-react';
import { useCart } from '../../context/CartContext';
import { useToast } from '../../context/ToastContext';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import EmptyState from '../../components/common/EmptyState';
import { formatCurrency, getErrorMessage, resolveMediaUrl } from '../../utils/formatters';

export default function CartPage() {
  const { cart, cartLoading, updateCartItem, removeCartItem, applyCoupon, removeCoupon } = useCart();
  const toast = useToast();
  const navigate = useNavigate();
  const [couponInput, setCouponInput] = useState('');
  const [applying, setApplying] = useState(false);
  const [busyItemId, setBusyItemId] = useState(null);

  if (cartLoading && !cart) return <LoadingSpinner fullScreen label="Loading your cart..." />;

  if (!cart || cart.items.length === 0) {
    return (
      <div className="max-w-7xl mx-auto px-4 py-12">
        <EmptyState
          icon={ShoppingBag}
          title="Your shopping cart is empty"
          description="Browse our catalog to add electronics, accessories, and daily essentials."
          action={
            <Link
              to="/products"
              className="px-6 py-3 rounded-xl bg-brand-600 text-white font-semibold text-sm hover:bg-brand-700"
            >
              Start Shopping
            </Link>
          }
        />
      </div>
    );
  }

  const handleQty = async (itemId, nextQty) => {
    if (busyItemId) return;
    setBusyItemId(itemId);
    try {
      await updateCartItem(itemId, nextQty);
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setBusyItemId(null);
    }
  };

  const handleRemoveItem = async (itemId) => {
    if (busyItemId) return;
    setBusyItemId(itemId);
    try {
      await removeCartItem(itemId);
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setBusyItemId(null);
    }
  };

  const handleRemoveCoupon = async () => {
    if (applying) return;
    setApplying(true);
    try {
      await removeCoupon();
      toast.success('Coupon removed.');
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setApplying(false);
    }
  };

  const handleApplyCoupon = async (e) => {
    e.preventDefault();
    if (!couponInput.trim()) return;
    setApplying(true);
    try {
      await applyCoupon(couponInput.trim());
      toast.success('Coupon applied!');
      setCouponInput('');
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setApplying(false);
    }
  };

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-10">
      <h1 className="text-3xl font-bold text-slate-900 mb-8">
        Shopping Cart ({cart.totalItems} items)
      </h1>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-8">
        {/* Cart Items */}
        <div className="lg:col-span-2 space-y-4">
          {cart.items.map((item) => (
            <div
              key={item.id}
              className="bg-white rounded-2xl border border-slate-200 p-4 sm:p-5 flex flex-col sm:flex-row items-start sm:items-center gap-4 shadow-sm"
            >
              <img
                src={
                  resolveMediaUrl(item.productImageUrl) ||
                  'https://images.unsplash.com/photo-1523275335684-37898b6baf30?auto=format&fit=crop&w=400&q=80'
                }
                alt={item.productName}
                className="w-24 h-24 rounded-xl object-cover bg-slate-100 shrink-0"
              />
              <div className="flex-1 min-w-0">
                <Link
                  to={`/products/${item.productSlug}`}
                  className="font-semibold text-slate-900 hover:text-brand-600 line-clamp-2"
                >
                  {item.productName}
                </Link>
                <div className="text-sm text-slate-500 mt-1">
                  Unit Price: <span className="font-semibold text-slate-800">{formatCurrency(item.unitPrice)}</span>
                </div>
                {!item.isAvailable && (
                  <p className="text-xs font-semibold text-rose-600 mt-1">
                    Only {item.availableStock} in stock — adjust quantity before checkout
                  </p>
                )}
              </div>

              <div className="flex items-center gap-4 w-full sm:w-auto justify-between sm:justify-end">
                <div className="flex items-center border border-slate-200 rounded-xl bg-slate-50">
                  <button
                    aria-label="Decrease quantity"
                    onClick={() => handleQty(item.id, Math.max(1, item.quantity - 1))}
                    disabled={item.quantity <= 1 || busyItemId === item.id}
                    className="p-2 text-slate-600 hover:text-slate-900 disabled:opacity-40"
                  >
                    <Minus className="w-4 h-4" />
                  </button>
                  <span className="w-9 text-center text-sm font-semibold">{item.quantity}</span>
                  <button
                    aria-label="Increase quantity"
                    onClick={() => handleQty(item.id, item.quantity + 1)}
                    disabled={item.quantity >= item.availableStock || busyItemId === item.id}
                    className="p-2 text-slate-600 hover:text-slate-900 disabled:opacity-40"
                  >
                    <Plus className="w-4 h-4" />
                  </button>
                </div>

                <div className="text-right min-w-[90px]">
                  <div className="font-bold text-slate-900">{formatCurrency(item.lineTotal)}</div>
                </div>

                <button
                  aria-label={`Remove ${item.productName}`}
                  onClick={() => handleRemoveItem(item.id)}
                  disabled={busyItemId === item.id}
                  className="p-2 text-slate-400 hover:text-rose-600 transition-colors disabled:opacity-40"
                  title="Remove"
                >
                  <Trash2 className="w-4 h-4" />
                </button>
              </div>
            </div>
          ))}
        </div>

        {/* Summary */}
        <div className="lg:col-span-1">
          <div className="bg-white rounded-2xl border border-slate-200 p-6 space-y-5 shadow-sm sticky top-24">
            <h2 className="text-lg font-bold text-slate-900">Order Summary</h2>

            {/* Coupon Box */}
            {cart.appliedCouponCode ? (
              <div className="flex items-center justify-between bg-emerald-50 border border-emerald-200 rounded-xl px-3.5 py-2.5 text-sm">
                <div className="flex items-center gap-2 text-emerald-800 font-semibold">
                  <Tag className="w-4 h-4" />
                  {cart.appliedCouponCode}
                </div>
                <button
                  onClick={handleRemoveCoupon}
                  disabled={applying}
                  className="text-xs font-semibold text-rose-600 hover:underline disabled:opacity-50"
                >
                  Remove
                </button>
              </div>
            ) : (
              <form onSubmit={handleApplyCoupon} className="flex gap-2">
                <input
                  type="text"
                  value={couponInput}
                  onChange={(e) => setCouponInput(e.target.value)}
                  placeholder="Coupon (e.g. WELCOME10)"
                  className="flex-1 px-3.5 py-2 rounded-xl border border-slate-200 text-sm uppercase focus:outline-none focus:border-brand-500"
                />
                <button
                  type="submit"
                  disabled={applying}
                  className="px-4 py-2 rounded-xl bg-slate-900 text-white text-sm font-semibold hover:bg-brand-600 transition-colors"
                >
                  Apply
                </button>
              </form>
            )}

            {cart.couponError && (
              <p className="text-xs text-rose-600 font-medium">{cart.couponError}</p>
            )}

            <div className="space-y-2.5 text-sm border-t border-slate-100 pt-4">
              <div className="flex justify-between text-slate-600">
                <span>Subtotal</span>
                <span className="font-medium text-slate-900">{formatCurrency(cart.subtotal)}</span>
              </div>
              {cart.discountAmount > 0 && (
                <div className="flex justify-between text-emerald-600">
                  <span>Discount</span>
                  <span className="font-semibold">-{formatCurrency(cart.discountAmount)}</span>
                </div>
              )}
              <div className="flex justify-between text-slate-600">
                <span>Tax (GST 18%)</span>
                <span className="font-medium text-slate-900">{formatCurrency(cart.taxAmount)}</span>
              </div>
              <div className="flex justify-between text-slate-600">
                <span>Shipping</span>
                <span className="font-medium text-slate-900">
                  {cart.shippingCharge === 0 ? (
                    <span className="text-emerald-600 font-semibold">FREE</span>
                  ) : (
                    formatCurrency(cart.shippingCharge)
                  )}
                </span>
              </div>
              <div className="flex justify-between text-base font-bold text-slate-900 border-t border-slate-100 pt-3">
                <span>Total Payable</span>
                <span>{formatCurrency(cart.totalAmount)}</span>
              </div>
            </div>

            <button
              onClick={() => navigate('/checkout')}
              className="w-full inline-flex items-center justify-center gap-2 py-3.5 rounded-xl bg-brand-600 hover:bg-brand-700 text-white font-semibold shadow-lg shadow-brand-500/20 transition-colors"
            >
              Proceed to Checkout
              <ArrowRight className="w-4 h-4" />
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}

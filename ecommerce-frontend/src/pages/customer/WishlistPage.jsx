import { Link } from 'react-router-dom';
import { Heart, ShoppingCart, Trash2 } from 'lucide-react';
import { useCart } from '../../context/CartContext';
import { useToast } from '../../context/ToastContext';
import EmptyState from '../../components/common/EmptyState';
import { formatCurrency, getErrorMessage, resolveMediaUrl } from '../../utils/formatters';

export default function WishlistPage() {
  const { wishlist, moveToCart, toggleWishlist } = useCart();
  const toast = useToast();
  const items = wishlist?.items || [];

  if (items.length === 0) {
    return (
      <div className="max-w-7xl mx-auto px-4 py-12">
        <EmptyState
          icon={Heart}
          title="Your wishlist is empty"
          description="Save products you love and move them to your cart whenever you're ready."
          action={
            <Link
              to="/products"
              className="px-6 py-3 rounded-xl bg-brand-600 text-white text-sm font-semibold hover:bg-brand-700"
            >
              Explore Products
            </Link>
          }
        />
      </div>
    );
  }

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-10">
      <h1 className="text-3xl font-bold text-slate-900 mb-8">My Wishlist ({items.length})</h1>
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-6">
        {items.map((item) => (
          <div
            key={item.id}
            className="bg-white rounded-2xl border border-slate-200 overflow-hidden shadow-sm flex flex-col"
          >
            <Link to={`/products/${item.productSlug}`} className="aspect-[4/3] bg-slate-100">
              <img
                src={resolveMediaUrl(item.productImageUrl) || 'https://images.unsplash.com/photo-1523275335684-37898b6baf30?auto=format&fit=crop&w=600&q=80'}
                alt={item.productName}
                className="w-full h-full object-cover"
              />
            </Link>
            <div className="p-4 flex-1 flex flex-col space-y-3">
              <Link to={`/products/${item.productSlug}`} className="font-semibold text-slate-900 line-clamp-2 text-sm">
                {item.productName}
              </Link>
              <div className="text-lg font-bold text-slate-900">{formatCurrency(item.price)}</div>
              <div className="mt-auto flex gap-2 pt-2">
                <button
                  onClick={async () => {
                    try {
                      await moveToCart(item.productId);
                      toast.success('Moved to cart');
                    } catch (err) {
                      toast.error(getErrorMessage(err));
                    }
                  }}
                  disabled={item.stockQuantity === 0}
                  className="flex-1 inline-flex items-center justify-center gap-1.5 py-2 rounded-xl bg-brand-600 hover:bg-brand-700 text-white text-xs font-semibold disabled:opacity-40"
                >
                  <ShoppingCart className="w-3.5 h-3.5" />
                  Move to Cart
                </button>
                <button
                  onClick={() => toggleWishlist(item.productId)}
                  className="p-2 rounded-xl border border-slate-200 text-slate-500 hover:text-rose-600"
                >
                  <Trash2 className="w-4 h-4" />
                </button>
              </div>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}

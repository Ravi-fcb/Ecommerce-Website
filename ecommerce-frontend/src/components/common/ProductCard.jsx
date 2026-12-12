import { Link, useNavigate } from 'react-router-dom';
import { Heart, ShoppingCart } from 'lucide-react';
import StarRating from './StarRating';
import { formatCurrency, getErrorMessage, resolveMediaUrl } from '../../utils/formatters';
import { useCart } from '../../context/CartContext';
import { useAuth } from '../../context/AuthContext';
import { useToast } from '../../context/ToastContext';

export default function ProductCard({ product }) {
  const { isAuthenticated, isAdmin } = useAuth();
  const { addToCart, toggleWishlist, isInWishlist } = useCart();
  const toast = useToast();
  const navigate = useNavigate();

  const wishlisted = isInWishlist(product.id);
  const discountPct =
    product.compareAtPrice && product.compareAtPrice > product.price
      ? Math.round(((product.compareAtPrice - product.price) / product.compareAtPrice) * 100)
      : 0;

  const handleAddToCart = async (e) => {
    e.preventDefault();
    if (!isAuthenticated) {
      toast.info('Please sign in to add items to your cart.');
      navigate('/login');
      return;
    }
    if (isAdmin) {
      toast.info('Switch to a customer account to shop.');
      return;
    }
    try {
      await addToCart(product.id, 1);
      toast.success(`Added "${product.name}" to cart`);
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  const handleWishlist = async (e) => {
    e.preventDefault();
    if (!isAuthenticated) {
      toast.info('Please sign in to save items to your wishlist.');
      navigate('/login');
      return;
    }
    try {
      const added = await toggleWishlist(product.id);
      toast.success(added ? 'Saved to wishlist' : 'Removed from wishlist');
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  return (
    <div className="group bg-white rounded-2xl border border-slate-200/80 overflow-hidden hover:shadow-xl hover:border-brand-200 transition-all duration-300 flex flex-col">
      <Link to={`/products/${product.slug}`} className="relative aspect-[4/3] bg-slate-100 overflow-hidden">
        <img
          src={
            resolveMediaUrl(product.imageUrl) ||
            'https://images.unsplash.com/photo-1523275335684-37898b6baf30?auto=format&fit=crop&w=800&q=80'
          }
          alt={product.name}
          className="w-full h-full object-cover group-hover:scale-105 transition-transform duration-500"
        />
        {discountPct > 0 && (
          <span className="absolute top-3 left-3 bg-rose-600 text-white text-xs font-bold px-2.5 py-1 rounded-full shadow">
            -{discountPct}%
          </span>
        )}
        {product.stockQuantity === 0 && (
          <span className="absolute top-3 right-12 bg-slate-900/85 text-white text-xs font-semibold px-2.5 py-1 rounded-full">
            Out of Stock
          </span>
        )}
        <button
          onClick={handleWishlist}
          aria-label="Toggle wishlist"
          className={`absolute top-3 right-3 w-9 h-9 rounded-full flex items-center justify-center shadow-md transition-colors ${
            wishlisted
              ? 'bg-rose-500 text-white'
              : 'bg-white/90 text-slate-600 hover:text-rose-500 hover:bg-white'
          }`}
        >
          <Heart className={`w-4 h-4 ${wishlisted ? 'fill-current' : ''}`} />
        </button>
      </Link>

      <div className="p-4 flex-1 flex flex-col">
        <div className="flex items-center justify-between text-xs text-slate-500 mb-1">
          <span className="font-medium text-brand-600">{product.categoryName}</span>
          {product.brand && <span>{product.brand}</span>}
        </div>

        <Link
          to={`/products/${product.slug}`}
          className="font-semibold text-slate-900 hover:text-brand-600 transition-colors line-clamp-2 text-sm sm:text-base leading-snug"
        >
          {product.name}
        </Link>

        <div className="mt-2">
          <StarRating rating={product.averageRating} count={product.reviewCount} />
        </div>

        <div className="mt-auto pt-4 flex items-center justify-between gap-2">
          <div>
            <div className="text-lg font-bold text-slate-900">{formatCurrency(product.price)}</div>
            {product.compareAtPrice && product.compareAtPrice > product.price && (
              <div className="text-xs text-slate-400 line-through">
                {formatCurrency(product.compareAtPrice)}
              </div>
            )}
          </div>

          <button
            onClick={handleAddToCart}
            disabled={product.stockQuantity === 0}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-slate-900 hover:bg-brand-600 text-white text-xs font-semibold transition-colors disabled:opacity-40 disabled:cursor-not-allowed"
          >
            <ShoppingCart className="w-3.5 h-3.5" />
            Add
          </button>
        </div>
      </div>
    </div>
  );
}

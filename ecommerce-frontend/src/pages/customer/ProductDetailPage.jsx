import { useEffect, useState } from 'react';
import { useNavigate, useParams, Link } from 'react-router-dom';
import {
  ShoppingCart,
  Heart,
  CheckCircle2,
  Truck,
  ShieldCheck,
  Minus,
  Plus,
  Star,
  ArrowLeft
} from 'lucide-react';
import { productsApi } from '../../api/productsApi';
import { useAuth } from '../../context/AuthContext';
import { useCart } from '../../context/CartContext';
import { useToast } from '../../context/ToastContext';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import StarRating from '../../components/common/StarRating';
import { formatCurrency, formatDate, getErrorMessage, resolveMediaUrl } from '../../utils/formatters';

export default function ProductDetailPage() {
  const { idOrSlug } = useParams();
  const navigate = useNavigate();
  const { isAuthenticated, isAdmin } = useAuth();
  const { addToCart, toggleWishlist, isInWishlist } = useCart();
  const toast = useToast();

  const [product, setProduct] = useState(null);
  const [reviews, setReviews] = useState([]);
  const [selectedImage, setSelectedImage] = useState('');
  const [quantity, setQuantity] = useState(1);
  const [loading, setLoading] = useState(true);
  const [submittingReview, setSubmittingReview] = useState(false);

  const [reviewForm, setReviewForm] = useState({ rating: 5, title: '', comment: '' });

  useEffect(() => {
    const loadDetail = async () => {
      setLoading(true);
      try {
        const prod = await productsApi.getProduct(idOrSlug);
        setProduct(prod);
        setSelectedImage(prod.imageUrl || prod.gallery?.[0] || '');
        const rev = await productsApi.getReviews(prod.id);
        setReviews(rev);
      } catch (err) {
        toast.error(getErrorMessage(err, 'Product not found.'));
        navigate('/products');
      } finally {
        setLoading(false);
      }
    };
    loadDetail();
  }, [idOrSlug, navigate, toast]);

  if (loading) return <LoadingSpinner fullScreen label="Loading product details..." />;
  if (!product) return null;

  const images = Array.from(
    new Set([product.imageUrl, ...(product.gallery || [])].filter(Boolean))
  );
  const wishlisted = isInWishlist(product.id);

  const handleAddToCart = async () => {
    if (!isAuthenticated) {
      toast.info('Please sign in to add items to cart.');
      navigate('/login');
      return;
    }
    if (isAdmin) {
      toast.info('Admin accounts cannot place customer orders.');
      return;
    }
    try {
      await addToCart(product.id, quantity);
      toast.success(`Added ${quantity} × "${product.name}" to cart`);
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  const handleReviewSubmit = async (e) => {
    e.preventDefault();
    if (!isAuthenticated) {
      navigate('/login');
      return;
    }
    setSubmittingReview(true);
    try {
      await productsApi.createReview(product.id, reviewForm);
      toast.success('Thank you! Your review has been published.');
      setReviewForm({ rating: 5, title: '', comment: '' });
      const [updatedProd, updatedReviews] = await Promise.all([
        productsApi.getProduct(product.id),
        productsApi.getReviews(product.id)
      ]);
      setProduct(updatedProd);
      setReviews(updatedReviews);
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setSubmittingReview(false);
    }
  };

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-10 space-y-14">
      <div>
        <Link
          to="/products"
          className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-600 hover:text-brand-600 mb-6"
        >
          <ArrowLeft className="w-4 h-4" /> Back to Catalog
        </Link>

        <div className="grid grid-cols-1 lg:grid-cols-2 gap-10 bg-white rounded-3xl border border-slate-200 p-6 sm:p-8 shadow-sm">
          {/* Image Gallery */}
          <div className="space-y-4">
            <div className="aspect-square rounded-2xl bg-slate-100 overflow-hidden border border-slate-100">
              <img
                src={
                  resolveMediaUrl(selectedImage) ||
                  'https://images.unsplash.com/photo-1523275335684-37898b6baf30?auto=format&fit=crop&w=900&q=80'
                }
                alt={product.name}
                className="w-full h-full object-cover"
              />
            </div>
            {images.length > 1 && (
              <div className="flex gap-3 overflow-x-auto pb-1">
                {images.map((img, idx) => (
                  <button
                    key={idx}
                    onClick={() => setSelectedImage(img)}
                    className={`w-20 h-20 rounded-xl overflow-hidden border-2 shrink-0 ${
                      selectedImage === img ? 'border-brand-600' : 'border-transparent opacity-70 hover:opacity-100'
                    }`}
                  >
                    <img src={resolveMediaUrl(img)} alt="" className="w-full h-full object-cover" />
                  </button>
                ))}
              </div>
            )}
          </div>

          {/* Info */}
          <div className="flex flex-col space-y-5">
            <div>
              <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-wider text-brand-600">
                <span>{product.categoryName}</span>
                {product.brand && <span>• {product.brand}</span>}
                <span className="text-slate-400">• SKU: {product.sku}</span>
              </div>
              <h1 className="text-2xl sm:text-3xl font-bold text-slate-900 mt-2">{product.name}</h1>
              <div className="mt-3 flex items-center gap-4">
                <StarRating rating={product.averageRating} count={product.reviewCount} size="lg" />
                <span className="text-xs text-slate-500">{product.soldCount} sold</span>
              </div>
            </div>

            <div className="flex items-baseline gap-3 py-4 border-y border-slate-100">
              <span className="text-3xl font-extrabold text-slate-900">
                {formatCurrency(product.price)}
              </span>
              {product.compareAtPrice && product.compareAtPrice > product.price && (
                <>
                  <span className="text-lg text-slate-400 line-through">
                    {formatCurrency(product.compareAtPrice)}
                  </span>
                  <span className="text-xs font-bold text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full">
                    Save {formatCurrency(product.compareAtPrice - product.price)}
                  </span>
                </>
              )}
            </div>

            <p className="text-slate-600 leading-relaxed text-sm sm:text-base">{product.description}</p>

            <div className="flex items-center gap-2 text-sm">
              {product.stockQuantity > 0 ? (
                <span className="inline-flex items-center gap-1.5 text-emerald-700 font-medium bg-emerald-50 px-3 py-1 rounded-full">
                  <CheckCircle2 className="w-4 h-4" />
                  In Stock ({product.stockQuantity} available)
                </span>
              ) : (
                <span className="inline-flex items-center gap-1.5 text-rose-700 font-medium bg-rose-50 px-3 py-1 rounded-full">
                  Currently Out of Stock
                </span>
              )}
            </div>

            {/* Quantity + Actions */}
            <div className="flex flex-wrap items-center gap-4 pt-2">
              <div className="flex items-center border border-slate-200 rounded-xl bg-slate-50">
                <button
                  onClick={() => setQuantity((q) => Math.max(1, q - 1))}
                  className="p-3 text-slate-600 hover:text-slate-900"
                >
                  <Minus className="w-4 h-4" />
                </button>
                <span className="w-10 text-center font-semibold text-sm">{quantity}</span>
                <button
                  onClick={() => setQuantity((q) => Math.min(product.stockQuantity || 1, q + 1))}
                  className="p-3 text-slate-600 hover:text-slate-900"
                >
                  <Plus className="w-4 h-4" />
                </button>
              </div>

              <button
                onClick={handleAddToCart}
                disabled={product.stockQuantity === 0}
                className="flex-1 min-w-[180px] inline-flex items-center justify-center gap-2 px-6 py-3.5 rounded-xl bg-brand-600 hover:bg-brand-700 text-white font-semibold shadow-md shadow-brand-500/20 transition-colors disabled:opacity-40"
              >
                <ShoppingCart className="w-5 h-5" />
                Add to Cart
              </button>

              <button
                onClick={async () => {
                  if (!isAuthenticated) return navigate('/login');
                  const added = await toggleWishlist(product.id);
                  toast.success(added ? 'Saved to wishlist' : 'Removed from wishlist');
                }}
                className={`p-3.5 rounded-xl border transition-colors ${
                  wishlisted
                    ? 'border-rose-200 bg-rose-50 text-rose-600'
                    : 'border-slate-200 text-slate-600 hover:bg-slate-50'
                }`}
                title="Add to Wishlist"
              >
                <Heart className={`w-5 h-5 ${wishlisted ? 'fill-current' : ''}`} />
              </button>
            </div>

            <div className="grid grid-cols-2 gap-3 pt-4 border-t border-slate-100 text-xs text-slate-500">
              <div className="flex items-center gap-2">
                <Truck className="w-4 h-4 text-brand-600" />
                Free shipping above ₹999
              </div>
              <div className="flex items-center gap-2">
                <ShieldCheck className="w-4 h-4 text-emerald-600" />
                100% Authentic Warranty
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* Reviews Section */}
      <section className="grid grid-cols-1 lg:grid-cols-3 gap-8">
        <div className="lg:col-span-1 bg-white rounded-2xl border border-slate-200 p-6 h-fit shadow-sm">
          <h3 className="text-lg font-bold text-slate-900 mb-4">Write a Review</h3>
          {isAuthenticated && !isAdmin ? (
            <form onSubmit={handleReviewSubmit} className="space-y-4">
              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1.5">Rating</label>
                <div className="flex gap-1.5">
                  {[1, 2, 3, 4, 5].map((star) => (
                    <button
                      type="button"
                      key={star}
                      onClick={() => setReviewForm((f) => ({ ...f, rating: star }))}
                      className="p-1"
                    >
                      <Star
                        className={`w-6 h-6 ${
                          star <= reviewForm.rating
                            ? 'text-amber-400 fill-amber-400'
                            : 'text-slate-200 fill-slate-200'
                        }`}
                      />
                    </button>
                  ))}
                </div>
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Review Title</label>
                <input
                  type="text"
                  required
                  value={reviewForm.title}
                  onChange={(e) => setReviewForm((f) => ({ ...f, title: e.target.value }))}
                  placeholder="Sum up your experience"
                  className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm focus:outline-none focus:border-brand-500"
                />
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Your Review</label>
                <textarea
                  rows={4}
                  required
                  value={reviewForm.comment}
                  onChange={(e) => setReviewForm((f) => ({ ...f, comment: e.target.value }))}
                  placeholder="Share product quality, fit, or performance..."
                  className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm focus:outline-none focus:border-brand-500"
                />
              </div>

              <button
                type="submit"
                disabled={submittingReview}
                className="w-full py-2.5 rounded-xl bg-slate-900 hover:bg-brand-600 text-white text-sm font-semibold transition-colors disabled:opacity-50"
              >
                {submittingReview ? 'Submitting...' : 'Submit Review'}
              </button>
            </form>
          ) : (
            <p className="text-sm text-slate-500">
              Please{' '}
              <Link to="/login" className="text-brand-600 font-semibold underline">
                sign in as a customer
              </Link>{' '}
              to leave a verified review.
            </p>
          )}
        </div>

        <div className="lg:col-span-2 space-y-4">
          <h3 className="text-lg font-bold text-slate-900">
            Customer Reviews ({reviews.length})
          </h3>
          {reviews.length === 0 ? (
            <div className="bg-white rounded-2xl border border-slate-200 p-8 text-center text-sm text-slate-500">
              No reviews yet. Be the first to review this product!
            </div>
          ) : (
            reviews.map((rev) => (
              <div
                key={rev.id}
                className="bg-white rounded-2xl border border-slate-200 p-5 space-y-2 shadow-sm"
              >
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2.5">
                    <span className="font-semibold text-slate-900 text-sm">{rev.userName}</span>
                    {rev.isVerifiedPurchase && (
                      <span className="text-[11px] font-semibold text-emerald-700 bg-emerald-50 px-2 py-0.5 rounded-full">
                        Verified Purchase
                      </span>
                    )}
                  </div>
                  <span className="text-xs text-slate-400">{formatDate(rev.createdAt)}</span>
                </div>
                <StarRating rating={rev.rating} />
                <h4 className="font-semibold text-slate-900 text-sm">{rev.title}</h4>
                <p className="text-sm text-slate-600 leading-relaxed">{rev.comment}</p>
                {rev.adminReply && (
                  <div className="mt-3 p-3 rounded-xl bg-slate-50 border border-slate-200 text-xs text-slate-700">
                    <span className="font-semibold text-brand-700">Store Response: </span>
                    {rev.adminReply}
                  </div>
                )}
              </div>
            ))
          )}
        </div>
      </section>
    </div>
  );
}

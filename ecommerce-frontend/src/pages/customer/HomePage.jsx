import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight, ShieldCheck, Truck, CreditCard, Sparkles } from 'lucide-react';
import { productsApi } from '../../api/productsApi';
import ProductCard from '../../components/common/ProductCard';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import { resolveMediaUrl } from '../../utils/formatters';

export default function HomePage() {
  const [featured, setFeatured] = useState([]);
  const [categories, setCategories] = useState([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    const loadHome = async () => {
      try {
        const [prodRes, catRes] = await Promise.all([
          productsApi.getProducts({ featured: true, pageSize: 8 }),
          productsApi.getCategories()
        ]);
        setFeatured(prodRes.items || []);
        setCategories(catRes || []);
      } catch {
        // Handled cleanly
      } finally {
        setLoading(false);
      }
    };
    loadHome();
  }, []);

  return (
    <div className="space-y-16">
      {/* Hero Banner */}
      <section className="relative bg-gradient-to-br from-slate-900 via-indigo-950 to-brand-900 text-white overflow-hidden">
        <div className="absolute inset-0 opacity-20 bg-[radial-gradient(#818cf8_1px,transparent_1px)] [background-size:24px_24px]" />
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-16 lg:py-24 relative grid lg:grid-cols-2 gap-12 items-center">
          <div className="space-y-6">
            <span className="inline-flex items-center gap-2 px-3.5 py-1.5 rounded-full bg-white/10 border border-white/20 text-xs font-semibold tracking-wide uppercase text-brand-200">
              <Sparkles className="w-3.5 h-3.5" />
              Season Drop • Use code WELCOME10 for 10% off
            </span>
            <h1 className="text-4xl sm:text-5xl lg:text-6xl font-extrabold tracking-tight leading-[1.1]">
              Curated Tech &amp; Lifestyle Essentials.
            </h1>
            <p className="text-slate-300 text-base sm:text-lg max-w-xl leading-relaxed">
              Discover flagship electronics, studio audio, ergonomic workspace gear, and minimalist everyday essentials with instant Razorpay checkout and live order tracking.
            </p>
            <div className="flex flex-wrap gap-4 pt-2">
              <Link
                to="/products"
                className="inline-flex items-center gap-2 px-6 py-3.5 rounded-xl bg-brand-500 hover:bg-brand-600 text-white font-semibold shadow-lg shadow-brand-500/30 transition-all"
              >
                Explore Catalog
                <ArrowRight className="w-4 h-4" />
              </Link>
              <Link
                to="/products?featured=true"
                className="inline-flex items-center gap-2 px-6 py-3.5 rounded-xl bg-white/10 hover:bg-white/20 border border-white/20 text-white font-semibold transition-all"
              >
                Featured Drops
              </Link>
            </div>
          </div>

          <div className="hidden lg:grid grid-cols-2 gap-4">
            <div className="space-y-4">
              <img
                src="https://images.unsplash.com/photo-1505740420928-5e560c06d30e?auto=format&fit=crop&w=600&q=80"
                alt="Studio Headphones"
                className="rounded-2xl object-cover h-52 w-full shadow-2xl border border-white/10"
              />
              <img
                src="https://images.unsplash.com/photo-1587829741301-dc798b83add3?auto=format&fit=crop&w=600&q=80"
                alt="Mechanical Keyboard"
                className="rounded-2xl object-cover h-40 w-full shadow-2xl border border-white/10"
              />
            </div>
            <div className="space-y-4 pt-8">
              <img
                src="https://images.unsplash.com/photo-1517336714731-489689fd1ca8?auto=format&fit=crop&w=600&q=80"
                alt="MacBook Air"
                className="rounded-2xl object-cover h-40 w-full shadow-2xl border border-white/10"
              />
              <img
                src="https://images.unsplash.com/photo-1523275335684-37898b6baf30?auto=format&fit=crop&w=600&q=80"
                alt="Smartwatch"
                className="rounded-2xl object-cover h-52 w-full shadow-2xl border border-white/10"
              />
            </div>
          </div>
        </div>
      </section>

      {/* Value Pillars */}
      <section className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
        <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
          <div className="bg-white rounded-2xl p-6 border border-slate-200/80 flex items-start gap-4 shadow-sm">
            <div className="w-11 h-11 rounded-xl bg-brand-50 text-brand-600 flex items-center justify-center shrink-0">
              <Truck className="w-5 h-5" />
            </div>
            <div>
              <h3 className="font-semibold text-slate-900">Free Express Delivery</h3>
              <p className="text-sm text-slate-500 mt-1">Complimentary shipping on all orders above ₹999 with real-time tracking.</p>
            </div>
          </div>

          <div className="bg-white rounded-2xl p-6 border border-slate-200/80 flex items-start gap-4 shadow-sm">
            <div className="w-11 h-11 rounded-xl bg-emerald-50 text-emerald-600 flex items-center justify-center shrink-0">
              <CreditCard className="w-5 h-5" />
            </div>
            <div>
              <h3 className="font-semibold text-slate-900">Verified Razorpay Checkout</h3>
              <p className="text-sm text-slate-500 mt-1">Server-verified amounts &amp; cryptographic signature validation on every payment.</p>
            </div>
          </div>

          <div className="bg-white rounded-2xl p-6 border border-slate-200/80 flex items-start gap-4 shadow-sm">
            <div className="w-11 h-11 rounded-xl bg-amber-50 text-amber-600 flex items-center justify-center shrink-0">
              <ShieldCheck className="w-5 h-5" />
            </div>
            <div>
              <h3 className="font-semibold text-slate-900">Easy Cancellations &amp; Refunds</h3>
              <p className="text-sm text-slate-500 mt-1">Instant stock &amp; payment refund handling for eligible orders from your dashboard.</p>
            </div>
          </div>
        </div>
      </section>

      {/* Categories */}
      <section className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
        <div className="flex items-end justify-between mb-8">
          <div>
            <h2 className="text-2xl sm:text-3xl font-bold text-slate-900">Shop by Category</h2>
            <p className="text-sm text-slate-500 mt-1">Explore curated collections across every department</p>
          </div>
          <Link to="/products" className="text-sm font-semibold text-brand-600 hover:text-brand-700 inline-flex items-center gap-1">
            View all <ArrowRight className="w-4 h-4" />
          </Link>
        </div>

        <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-5 gap-4">
          {categories.map((cat) => (
            <Link
              key={cat.id}
              to={`/products?category=${cat.slug}`}
              className="group relative rounded-2xl overflow-hidden aspect-[4/3] bg-slate-200 shadow-sm hover:shadow-xl transition-all"
            >
              <img
                src={resolveMediaUrl(cat.imageUrl) || 'https://images.unsplash.com/photo-1498049794561-7780e7231661?auto=format&fit=crop&w=600&q=80'}
                alt={cat.name}
                className="w-full h-full object-cover group-hover:scale-105 transition-transform duration-500"
              />
              <div className="absolute inset-0 bg-gradient-to-t from-slate-950/85 via-slate-950/20 to-transparent" />
              <div className="absolute bottom-3 left-3.5 right-3.5 text-white">
                <div className="font-semibold text-sm sm:text-base">{cat.name}</div>
                <div className="text-xs text-slate-300">{cat.productCount} products</div>
              </div>
            </Link>
          ))}
        </div>
      </section>

      {/* Featured Products */}
      <section className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
        <div className="flex items-end justify-between mb-8">
          <div>
            <h2 className="text-2xl sm:text-3xl font-bold text-slate-900">Featured Products</h2>
            <p className="text-sm text-slate-500 mt-1">Hand-picked bestsellers loved by customers</p>
          </div>
          <Link to="/products?featured=true" className="text-sm font-semibold text-brand-600 hover:text-brand-700 inline-flex items-center gap-1">
            See more <ArrowRight className="w-4 h-4" />
          </Link>
        </div>

        {loading ? (
          <LoadingSpinner label="Loading featured products..." />
        ) : (
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-6">
            {featured.map((product) => (
              <ProductCard key={product.id} product={product} />
            ))}
          </div>
        )}
      </section>
    </div>
  );
}

import { Link } from 'react-router-dom';
import { ShoppingBag, ShieldCheck } from 'lucide-react';

export default function Footer() {
  return (
    <footer className="bg-slate-900 text-slate-300 mt-16 border-t border-slate-800">
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-12 grid grid-cols-1 md:grid-cols-4 gap-8">
        <div className="space-y-3">
          <div className="flex items-center gap-2 text-white">
            <ShoppingBag className="w-6 h-6 text-brand-400" />
            <span className="text-lg font-bold">NexCart Commerce</span>
          </div>
          <p className="text-sm text-slate-400 leading-relaxed">
            Production-grade e-commerce storefront powered by ASP.NET Core 10, SQL Server, and Razorpay.
          </p>
        </div>

        <div>
          <h4 className="text-sm font-semibold text-white uppercase tracking-wider mb-3">Shop</h4>
          <ul className="space-y-2 text-sm">
            <li><Link to="/products" className="hover:text-white transition-colors">All Products</Link></li>
            <li><Link to="/products?featured=true" className="hover:text-white transition-colors">Featured Picks</Link></li>
            <li><Link to="/products?sortBy=popular" className="hover:text-white transition-colors">Best Sellers</Link></li>
          </ul>
        </div>

        <div>
          <h4 className="text-sm font-semibold text-white uppercase tracking-wider mb-3">Account</h4>
          <ul className="space-y-2 text-sm">
            <li><Link to="/orders" className="hover:text-white transition-colors">My Orders</Link></li>
            <li><Link to="/wishlist" className="hover:text-white transition-colors">Wishlist</Link></li>
            <li><Link to="/profile" className="hover:text-white transition-colors">Profile & Addresses</Link></li>
          </ul>
        </div>

        <div>
          <h4 className="text-sm font-semibold text-white uppercase tracking-wider mb-3">Administration</h4>
          <ul className="space-y-2 text-sm">
            <li>
              <Link to="/admin/login" className="inline-flex items-center gap-1.5 hover:text-white transition-colors">
                <ShieldCheck className="w-4 h-4 text-brand-400" />
                Admin Portal
              </Link>
            </li>
          </ul>
          <p className="text-xs text-slate-500 mt-4">
            Payments secured via Razorpay Test Mode & HMAC-SHA256 verification.
          </p>
        </div>
      </div>
      <div className="border-t border-slate-800 py-5 text-center text-xs text-slate-500">
        © {new Date().getFullYear()} NexCart E-Commerce Management System. All rights reserved.
      </div>
    </footer>
  );
}

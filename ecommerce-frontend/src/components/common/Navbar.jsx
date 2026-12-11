import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import {
  ShoppingBag,
  Heart,
  ShoppingCart,
  User,
  Search,
  LogOut,
  Package,
  ShieldCheck,
  Menu,
  X
} from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import { useCart } from '../../context/CartContext';

export default function Navbar() {
  const { user, isAuthenticated, isAdmin, logout } = useAuth();
  const { cartCount, wishlistCount } = useCart();
  const [searchTerm, setSearchTerm] = useState('');
  const [mobileOpen, setMobileOpen] = useState(false);
  const navigate = useNavigate();

  const handleSearch = (e) => {
    e.preventDefault();
    const q = searchTerm.trim();
    navigate(q ? `/products?search=${encodeURIComponent(q)}` : '/products');
    setMobileOpen(false);
  };

  const handleLogout = async () => {
    await logout();
    navigate('/');
    setMobileOpen(false);
  };

  return (
    <header className="sticky top-0 z-40 bg-white/95 backdrop-blur-md border-b border-slate-200">
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
        <div className="flex items-center justify-between h-16 gap-4">
          {/* Logo */}
          <Link to="/" className="flex items-center gap-2.5 shrink-0">
            <div className="w-9 h-9 rounded-xl bg-gradient-to-br from-brand-600 to-indigo-700 text-white flex items-center justify-center shadow-md shadow-brand-500/20">
              <ShoppingBag className="w-5 h-5" />
            </div>
            <span className="text-xl font-extrabold tracking-tight text-slate-900">
              Nex<span className="text-brand-600">Cart</span>
            </span>
          </Link>

          {/* Desktop Search */}
          <form onSubmit={handleSearch} className="hidden md:flex flex-1 max-w-md relative">
            <Search className="w-4 h-4 text-slate-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
            <input
              type="text"
              value={searchTerm}
              onChange={(e) => setSearchTerm(e.target.value)}
              placeholder="Search products, brands, SKUs..."
              className="w-full pl-10 pr-4 py-2 rounded-xl bg-slate-100 border border-transparent focus:bg-white focus:border-brand-500 focus:outline-none text-sm transition-all"
            />
          </form>

          {/* Desktop Nav Links & Actions */}
          <div className="hidden md:flex items-center gap-5">
            <Link
              to="/products"
              className="text-sm font-medium text-slate-700 hover:text-brand-600 transition-colors"
            >
              Shop
            </Link>

            {isAdmin && (
              <Link
                to="/admin"
                className="inline-flex items-center gap-1.5 text-sm font-semibold text-brand-700 bg-brand-50 px-3 py-1.5 rounded-lg hover:bg-brand-100 transition-colors"
              >
                <ShieldCheck className="w-4 h-4" />
                Admin Console
              </Link>
            )}

            {isAuthenticated && !isAdmin && (
              <>
                <Link
                  to="/orders"
                  className="text-sm font-medium text-slate-700 hover:text-brand-600 transition-colors flex items-center gap-1"
                >
                  <Package className="w-4 h-4" />
                  Orders
                </Link>

                <Link
                  to="/wishlist"
                  className="relative p-2 text-slate-600 hover:text-rose-600 transition-colors"
                  title="Wishlist"
                >
                  <Heart className="w-5 h-5" />
                  {wishlistCount > 0 && (
                    <span className="absolute -top-0.5 -right-0.5 w-4 h-4 rounded-full bg-rose-500 text-white text-[10px] font-bold flex items-center justify-center">
                      {wishlistCount}
                    </span>
                  )}
                </Link>

                <Link
                  to="/cart"
                  className="relative p-2 text-slate-600 hover:text-brand-600 transition-colors"
                  title="Cart"
                >
                  <ShoppingCart className="w-5 h-5" />
                  {cartCount > 0 && (
                    <span className="absolute -top-0.5 -right-0.5 w-4 h-4 rounded-full bg-brand-600 text-white text-[10px] font-bold flex items-center justify-center">
                      {cartCount}
                    </span>
                  )}
                </Link>
              </>
            )}

            {isAuthenticated ? (
              <div className="flex items-center gap-3 pl-3 border-l border-slate-200">
                <Link
                  to={isAdmin ? '/admin' : '/profile'}
                  className="flex items-center gap-2 text-sm font-medium text-slate-700 hover:text-brand-600"
                >
                  <div className="w-8 h-8 rounded-full bg-brand-100 text-brand-700 flex items-center justify-center font-bold text-xs">
                    {user?.fullName?.charAt(0)?.toUpperCase() || 'U'}
                  </div>
                  <span className="max-w-[110px] truncate">{user?.fullName}</span>
                </Link>
                <button
                  onClick={handleLogout}
                  className="p-2 text-slate-400 hover:text-rose-600 transition-colors"
                  title="Sign out"
                >
                  <LogOut className="w-4 h-4" />
                </button>
              </div>
            ) : (
              <div className="flex items-center gap-2.5">
                <Link
                  to="/login"
                  className="px-4 py-2 rounded-xl text-sm font-semibold text-slate-700 hover:bg-slate-100 transition-colors"
                >
                  Sign In
                </Link>
                <Link
                  to="/register"
                  className="px-4 py-2 rounded-xl text-sm font-semibold bg-brand-600 text-white hover:bg-brand-700 shadow-sm transition-colors"
                >
                  Register
                </Link>
              </div>
            )}
          </div>

          {/* Mobile Menu Button */}
          <button
            onClick={() => setMobileOpen(!mobileOpen)}
            className="md:hidden p-2 rounded-lg text-slate-600 hover:bg-slate-100"
          >
            {mobileOpen ? <X className="w-6 h-6" /> : <Menu className="w-6 h-6" />}
          </button>
        </div>

        {/* Mobile Drawer */}
        {mobileOpen && (
          <div className="md:hidden py-4 border-t border-slate-100 space-y-3">
            <form onSubmit={handleSearch} className="relative">
              <Search className="w-4 h-4 text-slate-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
              <input
                type="text"
                value={searchTerm}
                onChange={(e) => setSearchTerm(e.target.value)}
                placeholder="Search products..."
                className="w-full pl-10 pr-4 py-2 rounded-xl bg-slate-100 text-sm"
              />
            </form>
            <div className="flex flex-col gap-2">
              <Link to="/products" onClick={() => setMobileOpen(false)} className="px-3 py-2 rounded-lg hover:bg-slate-50 text-sm font-medium">
                All Products
              </Link>
              {isAuthenticated && !isAdmin && (
                <>
                  <Link to="/cart" onClick={() => setMobileOpen(false)} className="px-3 py-2 rounded-lg hover:bg-slate-50 text-sm font-medium">
                    Cart ({cartCount})
                  </Link>
                  <Link to="/wishlist" onClick={() => setMobileOpen(false)} className="px-3 py-2 rounded-lg hover:bg-slate-50 text-sm font-medium">
                    Wishlist ({wishlistCount})
                  </Link>
                  <Link to="/orders" onClick={() => setMobileOpen(false)} className="px-3 py-2 rounded-lg hover:bg-slate-50 text-sm font-medium">
                    My Orders
                  </Link>
                  <Link to="/profile" onClick={() => setMobileOpen(false)} className="px-3 py-2 rounded-lg hover:bg-slate-50 text-sm font-medium">
                    Profile & Addresses
                  </Link>
                </>
              )}
              {isAdmin && (
                <Link to="/admin" onClick={() => setMobileOpen(false)} className="px-3 py-2 rounded-lg bg-brand-50 text-brand-700 text-sm font-semibold">
                  Admin Dashboard
                </Link>
              )}
              {isAuthenticated ? (
                <button onClick={handleLogout} className="px-3 py-2 rounded-lg text-left text-rose-600 text-sm font-medium">
                  Sign Out
                </button>
              ) : (
                <div className="flex gap-2 pt-2">
                  <Link to="/login" onClick={() => setMobileOpen(false)} className="flex-1 text-center py-2 rounded-xl border border-slate-200 text-sm font-semibold">
                    Sign In
                  </Link>
                  <Link to="/register" onClick={() => setMobileOpen(false)} className="flex-1 text-center py-2 rounded-xl bg-brand-600 text-white text-sm font-semibold">
                    Register
                  </Link>
                </div>
              )}
            </div>
          </div>
        )}
      </div>
    </header>
  );
}

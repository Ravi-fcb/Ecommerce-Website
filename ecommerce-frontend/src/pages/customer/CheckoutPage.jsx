import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { MapPin, Plus, ShieldCheck, ArrowRight } from 'lucide-react';
import { useCart } from '../../context/CartContext';
import { useToast } from '../../context/ToastContext';
import { ordersApi } from '../../api/ordersApi';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import { formatCurrency, getErrorMessage } from '../../utils/formatters';

export default function CheckoutPage() {
  const { cart, refreshCart } = useCart();
  const toast = useToast();
  const navigate = useNavigate();

  const [addresses, setAddresses] = useState([]);
  const [selectedAddressId, setSelectedAddressId] = useState('');
  const [useNewAddress, setUseNewAddress] = useState(false);
  const [notes, setNotes] = useState('');
  const [loading, setLoading] = useState(true);
  const [placing, setPlacing] = useState(false);

  const [newAddress, setNewAddress] = useState({
    fullName: '',
    phone: '',
    addressLine1: '',
    addressLine2: '',
    city: '',
    state: '',
    postalCode: '',
    country: 'India',
    addressType: 'Home',
    isDefault: true
  });

  useEffect(() => {
    const load = async () => {
      try {
        const list = await ordersApi.getAddresses();
        setAddresses(list);
        const def = list.find((a) => a.isDefault) || list[0];
        if (def) {
          setSelectedAddressId(def.id);
        } else {
          setUseNewAddress(true);
        }
      } catch {
        setUseNewAddress(true);
      } finally {
        setLoading(false);
      }
    };
    load();
  }, []);

  useEffect(() => {
    if (!loading && (!cart || cart.items.length === 0)) {
      navigate('/cart', { replace: true });
    }
  }, [loading, cart, navigate]);

  if (loading) return <LoadingSpinner fullScreen label="Preparing checkout..." />;

  if (!cart || cart.items.length === 0) {
    return null;
  }

  const handlePlaceOrder = async (e) => {
    e.preventDefault();
    if (placing) return;
    setPlacing(true);
    try {
      let addressId = selectedAddressId;
      let shippingAddress = null;

      if (useNewAddress) {
        const created = await ordersApi.createAddress(newAddress);
        addressId = created.id;
        setAddresses((prev) => [created, ...prev]);
        setSelectedAddressId(created.id);
        setUseNewAddress(false);
      }

      const order = await ordersApi.checkout({
        addressId: addressId || null,
        shippingAddress,
        couponCode: cart.appliedCouponCode,
        notes: notes.trim() || null
      });

      await refreshCart();
      toast.success(`Order ${order.orderNumber} created! Proceed to payment.`);
      navigate(`/payment/${order.id}`);
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setPlacing(false);
    }
  };

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-10">
      <h1 className="text-3xl font-bold text-slate-900 mb-8">Checkout</h1>

      <form onSubmit={handlePlaceOrder} className="grid grid-cols-1 lg:grid-cols-3 gap-8">
        <div className="lg:col-span-2 space-y-6">
          <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm space-y-5">
            <div className="flex items-center justify-between">
              <h2 className="text-lg font-bold text-slate-900 flex items-center gap-2">
                <MapPin className="w-5 h-5 text-brand-600" />
                Shipping Address
              </h2>
              {addresses.length > 0 && (
                <button
                  type="button"
                  onClick={() => setUseNewAddress(!useNewAddress)}
                  className="text-sm font-semibold text-brand-600 hover:underline flex items-center gap-1"
                >
                  <Plus className="w-4 h-4" />
                  {useNewAddress ? 'Use Saved Address' : 'Add New Address'}
                </button>
              )}
            </div>

            {!useNewAddress && addresses.length > 0 ? (
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                {addresses.map((addr) => (
                  <label
                    key={addr.id}
                    className={`p-4 rounded-xl border-2 cursor-pointer transition-all ${
                      selectedAddressId === addr.id
                        ? 'border-brand-600 bg-brand-50/40'
                        : 'border-slate-200 hover:border-slate-300'
                    }`}
                  >
                    <div className="flex items-start gap-3">
                      <input
                        type="radio"
                        name="addressId"
                        checked={selectedAddressId === addr.id}
                        onChange={() => setSelectedAddressId(addr.id)}
                        className="mt-1 text-brand-600"
                      />
                      <div className="text-sm space-y-0.5">
                        <div className="font-semibold text-slate-900 flex items-center gap-2">
                          {addr.fullName}
                          <span className="text-[11px] bg-slate-100 text-slate-600 px-2 py-0.5 rounded-full">
                            {addr.addressType}
                          </span>
                        </div>
                        <p className="text-slate-600">{addr.addressLine1}</p>
                        {addr.addressLine2 && <p className="text-slate-600">{addr.addressLine2}</p>}
                        <p className="text-slate-600">
                          {addr.city}, {addr.state} - {addr.postalCode}
                        </p>
                        <p className="text-slate-500 text-xs">Phone: {addr.phone}</p>
                      </div>
                    </div>
                  </label>
                ))}
              </div>
            ) : (
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Full Name</label>
                  <input
                    required
                    value={newAddress.fullName}
                    onChange={(e) => setNewAddress((a) => ({ ...a, fullName: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Phone</label>
                  <input
                    required
                    value={newAddress.phone}
                    onChange={(e) => setNewAddress((a) => ({ ...a, phone: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
                <div className="sm:col-span-2">
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Address Line 1</label>
                  <input
                    required
                    value={newAddress.addressLine1}
                    onChange={(e) => setNewAddress((a) => ({ ...a, addressLine1: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
                <div className="sm:col-span-2">
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Address Line 2 (Optional)</label>
                  <input
                    value={newAddress.addressLine2}
                    onChange={(e) => setNewAddress((a) => ({ ...a, addressLine2: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">City</label>
                  <input
                    required
                    value={newAddress.city}
                    onChange={(e) => setNewAddress((a) => ({ ...a, city: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">State</label>
                  <input
                    required
                    value={newAddress.state}
                    onChange={(e) => setNewAddress((a) => ({ ...a, state: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Postal Code</label>
                  <input
                    required
                    value={newAddress.postalCode}
                    onChange={(e) => setNewAddress((a) => ({ ...a, postalCode: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Country</label>
                  <input
                    required
                    value={newAddress.country}
                    onChange={(e) => setNewAddress((a) => ({ ...a, country: e.target.value }))}
                    className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
                  />
                </div>
              </div>
            )}
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm space-y-3">
            <label className="block text-sm font-semibold text-slate-900">
              Delivery Notes (Optional)
            </label>
            <textarea
              rows={2}
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              placeholder="Gate code, preferred delivery slot, etc."
              className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
            />
          </div>
        </div>

        {/* Order Review */}
        <div className="lg:col-span-1">
          <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm space-y-5 sticky top-24">
            <h2 className="text-lg font-bold text-slate-900">Order Review</h2>

            <div className="space-y-3 max-h-60 overflow-y-auto pr-1">
              {cart.items.map((item) => (
                <div key={item.id} className="flex items-center justify-between gap-3 text-sm">
                  <div className="min-w-0">
                    <div className="font-medium text-slate-800 truncate">{item.productName}</div>
                    <div className="text-xs text-slate-500">Qty: {item.quantity}</div>
                  </div>
                  <div className="font-semibold text-slate-900 shrink-0">
                    {formatCurrency(item.lineTotal)}
                  </div>
                </div>
              ))}
            </div>

            <div className="space-y-2 text-sm border-t border-slate-100 pt-4">
              <div className="flex justify-between text-slate-600">
                <span>Subtotal</span>
                <span>{formatCurrency(cart.subtotal)}</span>
              </div>
              {cart.discountAmount > 0 && (
                <div className="flex justify-between text-emerald-600">
                  <span>Coupon ({cart.appliedCouponCode})</span>
                  <span>-{formatCurrency(cart.discountAmount)}</span>
                </div>
              )}
              <div className="flex justify-between text-slate-600">
                <span>Tax</span>
                <span>{formatCurrency(cart.taxAmount)}</span>
              </div>
              <div className="flex justify-between text-slate-600">
                <span>Shipping</span>
                <span>{cart.shippingCharge === 0 ? 'FREE' : formatCurrency(cart.shippingCharge)}</span>
              </div>
              <div className="flex justify-between text-base font-bold text-slate-900 border-t border-slate-100 pt-3">
                <span>Total Payable</span>
                <span>{formatCurrency(cart.totalAmount)}</span>
              </div>
            </div>

            <button
              type="submit"
              disabled={placing}
              className="w-full inline-flex items-center justify-center gap-2 py-3.5 rounded-xl bg-brand-600 hover:bg-brand-700 text-white font-semibold shadow-lg transition-colors disabled:opacity-50"
            >
              {placing ? 'Creating Order...' : 'Continue to Payment'}
              <ArrowRight className="w-4 h-4" />
            </button>

            <div className="flex items-center justify-center gap-2 text-xs text-slate-500">
              <ShieldCheck className="w-4 h-4 text-emerald-600" />
              Final total verified server-side
            </div>
          </div>
        </div>
      </form>
    </div>
  );
}

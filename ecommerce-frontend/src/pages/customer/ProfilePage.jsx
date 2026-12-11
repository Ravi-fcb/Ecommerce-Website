import { useEffect, useState } from 'react';
import { User, MapPin, Lock, Trash2, Plus } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import { authApi } from '../../api/authApi';
import { ordersApi } from '../../api/ordersApi';
import { useToast } from '../../context/ToastContext';
import { getErrorMessage } from '../../utils/formatters';

export default function ProfilePage() {
  const { user, updateUser } = useAuth();
  const toast = useToast();

  const [profileForm, setProfileForm] = useState({
    fullName: user?.fullName || '',
    phoneNumber: user?.phoneNumber || ''
  });
  const [passwordForm, setPasswordForm] = useState({ currentPassword: '', newPassword: '' });
  const [addresses, setAddresses] = useState([]);
  const [showAddrForm, setShowAddrForm] = useState(false);
  const [addrForm, setAddrForm] = useState({
    fullName: '',
    phone: '',
    addressLine1: '',
    addressLine2: '',
    city: '',
    state: '',
    postalCode: '',
    country: 'India',
    addressType: 'Home',
    isDefault: false
  });

  const loadAddresses = () => ordersApi.getAddresses().then(setAddresses).catch(() => {});

  useEffect(() => {
    loadAddresses();
  }, []);

  const handleSaveProfile = async (e) => {
    e.preventDefault();
    try {
      const updated = await authApi.updateProfile(profileForm);
      updateUser(updated);
      toast.success('Profile updated.');
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  const handleChangePassword = async (e) => {
    e.preventDefault();
    try {
      await authApi.changePassword(passwordForm);
      setPasswordForm({ currentPassword: '', newPassword: '' });
      toast.success('Password changed successfully.');
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  const handleAddAddress = async (e) => {
    e.preventDefault();
    try {
      await ordersApi.createAddress(addrForm);
      toast.success('Address added.');
      setShowAddrForm(false);
      setAddrForm({
        fullName: '',
        phone: '',
        addressLine1: '',
        addressLine2: '',
        city: '',
        state: '',
        postalCode: '',
        country: 'India',
        addressType: 'Home',
        isDefault: false
      });
      loadAddresses();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  const handleDeleteAddress = async (id) => {
    try {
      await ordersApi.deleteAddress(id);
      toast.success('Address removed.');
      loadAddresses();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  return (
    <div className="max-w-5xl mx-auto px-4 sm:px-6 lg:px-8 py-10 space-y-8">
      <h1 className="text-3xl font-bold text-slate-900">Profile &amp; Addresses</h1>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
        <form onSubmit={handleSaveProfile} className="bg-white rounded-2xl border border-slate-200 p-6 space-y-4 shadow-sm">
          <h2 className="font-bold text-slate-900 flex items-center gap-2">
            <User className="w-5 h-5 text-brand-600" /> Account Details
          </h2>
          <div>
            <label className="block text-xs font-semibold text-slate-600 mb-1">Email</label>
            <input disabled value={user?.email || ''} className="w-full px-3.5 py-2 rounded-xl border border-slate-200 bg-slate-50 text-sm text-slate-500" />
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-600 mb-1">Full Name</label>
            <input
              required
              value={profileForm.fullName}
              onChange={(e) => setProfileForm((f) => ({ ...f, fullName: e.target.value }))}
              className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-600 mb-1">Phone Number</label>
            <input
              value={profileForm.phoneNumber}
              onChange={(e) => setProfileForm((f) => ({ ...f, phoneNumber: e.target.value }))}
              className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
            />
          </div>
          <button className="px-5 py-2.5 rounded-xl bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold">
            Save Changes
          </button>
        </form>

        <form onSubmit={handleChangePassword} className="bg-white rounded-2xl border border-slate-200 p-6 space-y-4 shadow-sm">
          <h2 className="font-bold text-slate-900 flex items-center gap-2">
            <Lock className="w-5 h-5 text-brand-600" /> Security
          </h2>
          <div>
            <label className="block text-xs font-semibold text-slate-600 mb-1">Current Password</label>
            <input
              type="password"
              required
              value={passwordForm.currentPassword}
              onChange={(e) => setPasswordForm((f) => ({ ...f, currentPassword: e.target.value }))}
              className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-600 mb-1">New Password</label>
            <input
              type="password"
              required
              minLength={8}
              value={passwordForm.newPassword}
              onChange={(e) => setPasswordForm((f) => ({ ...f, newPassword: e.target.value }))}
              className="w-full px-3.5 py-2 rounded-xl border border-slate-200 text-sm"
            />
          </div>
          <button className="px-5 py-2.5 rounded-xl bg-slate-900 hover:bg-brand-600 text-white text-sm font-semibold">
            Update Password
          </button>
        </form>
      </div>

      {/* Saved Addresses */}
      <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm space-y-5">
        <div className="flex items-center justify-between">
          <h2 className="font-bold text-slate-900 flex items-center gap-2">
            <MapPin className="w-5 h-5 text-brand-600" /> Saved Addresses
          </h2>
          <button
            onClick={() => setShowAddrForm(!showAddrForm)}
            className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-brand-50 text-brand-700 text-xs font-semibold hover:bg-brand-100"
          >
            <Plus className="w-4 h-4" /> Add Address
          </button>
        </div>

        {showAddrForm && (
          <form onSubmit={handleAddAddress} className="grid grid-cols-1 sm:grid-cols-2 gap-4 p-4 rounded-2xl bg-slate-50 border border-slate-200">
            <input required placeholder="Full Name" value={addrForm.fullName} onChange={(e) => setAddrForm((a) => ({ ...a, fullName: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm bg-white" />
            <input required placeholder="Phone" value={addrForm.phone} onChange={(e) => setAddrForm((a) => ({ ...a, phone: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm bg-white" />
            <input required placeholder="Address Line 1" value={addrForm.addressLine1} onChange={(e) => setAddrForm((a) => ({ ...a, addressLine1: e.target.value }))} className="sm:col-span-2 px-3.5 py-2 rounded-xl border border-slate-200 text-sm bg-white" />
            <input required placeholder="City" value={addrForm.city} onChange={(e) => setAddrForm((a) => ({ ...a, city: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm bg-white" />
            <input required placeholder="State" value={addrForm.state} onChange={(e) => setAddrForm((a) => ({ ...a, state: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm bg-white" />
            <input required placeholder="Postal Code" value={addrForm.postalCode} onChange={(e) => setAddrForm((a) => ({ ...a, postalCode: e.target.value }))} className="px-3.5 py-2 rounded-xl border border-slate-200 text-sm bg-white" />
            <label className="flex items-center gap-2 text-sm text-slate-700">
              <input type="checkbox" checked={addrForm.isDefault} onChange={(e) => setAddrForm((a) => ({ ...a, isDefault: e.target.checked }))} />
              Set as default address
            </label>
            <div className="sm:col-span-2 flex gap-2">
              <button type="submit" className="px-4 py-2 rounded-xl bg-brand-600 text-white text-sm font-semibold">Save Address</button>
              <button type="button" onClick={() => setShowAddrForm(false)} className="px-4 py-2 rounded-xl border border-slate-200 bg-white text-sm">Cancel</button>
            </div>
          </form>
        )}

        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          {addresses.map((addr) => (
            <div key={addr.id} className="p-4 rounded-xl border border-slate-200 flex justify-between items-start gap-3">
              <div className="text-sm space-y-0.5">
                <div className="font-semibold text-slate-900 flex items-center gap-2">
                  {addr.fullName}
                  {addr.isDefault && (
                    <span className="text-[11px] bg-brand-50 text-brand-700 px-2 py-0.5 rounded-full">Default</span>
                  )}
                </div>
                <p className="text-slate-600">{addr.addressLine1}</p>
                <p className="text-slate-600">{addr.city}, {addr.state} - {addr.postalCode}</p>
                <p className="text-slate-500 text-xs">{addr.phone}</p>
              </div>
              <button onClick={() => handleDeleteAddress(addr.id)} className="text-slate-400 hover:text-rose-600 p-1">
                <Trash2 className="w-4 h-4" />
              </button>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}

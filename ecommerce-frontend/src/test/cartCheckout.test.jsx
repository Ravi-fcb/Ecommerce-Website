import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { ToastProvider } from '../context/ToastContext';
import CartPage from '../pages/customer/CartPage';
import CheckoutPage from '../pages/customer/CheckoutPage';
import { ordersApi } from '../api/ordersApi';

const mockCartState = {
  cart: {
    id: 'c1',
    items: [
      {
        id: 'ci1',
        productId: 'p1',
        productName: 'Wireless Headphones',
        productSlug: 'wireless-headphones',
        unitPrice: 2000,
        quantity: 2,
        availableStock: 5,
        isAvailable: true,
        lineTotal: 4000
      }
    ],
    appliedCouponCode: null,
    subtotal: 4000,
    discountAmount: 0,
    taxAmount: 720,
    shippingCharge: 0,
    totalAmount: 4720,
    totalItems: 2
  },
  cartLoading: false,
  updateCartItem: vi.fn(),
  removeCartItem: vi.fn(),
  applyCoupon: vi.fn(),
  removeCoupon: vi.fn(),
  refreshCart: vi.fn()
};

vi.mock('../context/CartContext', () => ({
  useCart: () => mockCartState
}));

vi.mock('../api/ordersApi', () => ({
  ordersApi: {
    getAddresses: vi.fn(),
    createAddress: vi.fn(),
    checkout: vi.fn()
  }
}));

describe('Cart & Checkout Interactions', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('CartPage updates quantity, handles coupon errors, and removes items', async () => {
    mockCartState.updateCartItem.mockResolvedValueOnce({ ...mockCartState.cart, totalItems: 3 });
    mockCartState.applyCoupon.mockRejectedValueOnce({
      response: { data: { message: 'Invalid or inactive coupon code.' } }
    });
    mockCartState.removeCartItem.mockResolvedValueOnce({ ...mockCartState.cart, items: [] });

    render(
      <MemoryRouter>
        <ToastProvider>
          <CartPage />
        </ToastProvider>
      </MemoryRouter>
    );

    expect(screen.getByText('Wireless Headphones')).toBeInTheDocument();

    fireEvent.click(screen.getByLabelText('Increase quantity'));
    await waitFor(() => {
      expect(mockCartState.updateCartItem).toHaveBeenCalledWith('ci1', 3);
    });

    const couponInput = screen.getByPlaceholderText(/Coupon/i);
    fireEvent.change(couponInput, { target: { value: 'BADCODE' } });
    fireEvent.click(screen.getByRole('button', { name: 'Apply' }));
    expect(await screen.findByText('Invalid or inactive coupon code.')).toBeInTheDocument();

    fireEvent.click(screen.getByLabelText('Remove Wireless Headphones'));
    await waitFor(() => {
      expect(mockCartState.removeCartItem).toHaveBeenCalledWith('ci1');
    });
  });

  it('CheckoutPage loads saved address, submits order, and navigates to payment', async () => {
    ordersApi.getAddresses.mockResolvedValueOnce([
      {
        id: 'addr-1',
        fullName: 'Priya Sharma',
        phone: '+91-9876543210',
        addressLine1: '42 Indiranagar',
        city: 'Bengaluru',
        state: 'Karnataka',
        postalCode: '560038',
        addressType: 'Home',
        isDefault: true
      }
    ]);
    ordersApi.checkout.mockResolvedValueOnce({
      id: 'ord-123',
      orderNumber: 'ORD-2026-1001'
    });
    mockCartState.refreshCart.mockResolvedValueOnce();

    render(
      <MemoryRouter initialEntries={['/checkout']}>
        <ToastProvider>
          <Routes>
            <Route path="/checkout" element={<CheckoutPage />} />
            <Route path="/payment/:orderId" element={<div>Payment Screen</div>} />
          </Routes>
        </ToastProvider>
      </MemoryRouter>
    );

    expect(await screen.findByText('Priya Sharma')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /Continue to Payment/i }));

    expect(await screen.findByText('Payment Screen')).toBeInTheDocument();
    expect(ordersApi.checkout).toHaveBeenCalledWith(
      expect.objectContaining({ addressId: 'addr-1' })
    );
  });
});

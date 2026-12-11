import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { ToastProvider } from '../context/ToastContext';
import PaymentPage from '../pages/customer/PaymentPage';
import OrderConfirmationPage from '../pages/customer/OrderConfirmationPage';
import AdminOrdersPage from '../pages/admin/AdminOrdersPage';
import { ordersApi, paymentsApi } from '../api/ordersApi';
import { adminApi } from '../api/adminApi';

vi.mock('../api/ordersApi', () => ({
  ordersApi: {
    getOrder: vi.fn()
  },
  paymentsApi: {
    createRazorpayOrder: vi.fn(),
    verifyPayment: vi.fn(),
    recordFailure: vi.fn(),
    mockComplete: vi.fn()
  }
}));

vi.mock('../api/adminApi', () => ({
  adminApi: {
    getOrders: vi.fn(),
    updateOrderStatus: vi.fn(),
    refundOrder: vi.fn()
  }
}));

describe('Payment Flow, Confirmation Guard & Admin Refund UI', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('PaymentPage handles failure safely with retry and redirects on verified payment', async () => {
    ordersApi.getOrder.mockResolvedValue({
      id: 'ord-1',
      orderNumber: 'ORD-100',
      paymentStatus: 'Pending',
      totalAmount: 2360,
      items: [{ id: 'i1', productName: 'Laptop Stand', quantity: 1, lineTotal: 2360 }]
    });

    paymentsApi.createRazorpayOrder.mockResolvedValue({
      orderId: 'ord-1',
      orderNumber: 'ORD-100',
      razorpayOrderId: 'order_mock_123',
      amountInSubunits: 236000,
      amount: 2360,
      currency: 'INR',
      isMockMode: true
    });
    paymentsApi.recordFailure.mockResolvedValueOnce({ message: 'Failure recorded' });
    paymentsApi.mockComplete.mockResolvedValueOnce({
      razorpayOrderId: 'order_mock_123',
      razorpayPaymentId: 'pay_mock_123',
      razorpaySignature: 'sig_123'
    });
    paymentsApi.verifyPayment.mockResolvedValueOnce({ id: 'ord-1', status: 'Confirmed', paymentStatus: 'Paid' });

    render(
      <MemoryRouter initialEntries={['/payment/ord-1']}>
        <ToastProvider>
          <Routes>
            <Route path="/payment/:orderId" element={<PaymentPage />} />
            <Route path="/order-confirmation/:orderId" element={<div>Confirmed Destination</div>} />
          </Routes>
        </ToastProvider>
      </MemoryRouter>
    );

    const payBtn = await screen.findByRole('button', { name: /Pay .* with Razorpay/i });
    fireEvent.click(payBtn);

    // Simulate failure first -> shows error and Retry button
    const failBtn = await screen.findByRole('button', { name: /Simulate Payment Failure/i });
    fireEvent.click(failBtn);

    expect(await screen.findByText(/Payment Incomplete/i)).toBeInTheDocument();
    const retryBtn = screen.getByRole('button', { name: /Retry Payment/i });
    fireEvent.click(retryBtn);

    // Now simulate success
    const successBtn = await screen.findByRole('button', { name: /Simulate Payment Success/i });
    fireEvent.click(successBtn);

    expect(await screen.findByText('Confirmed Destination')).toBeInTheDocument();
  });

  it('OrderConfirmationPage never displays Order Confirmed for unpaid orders', async () => {
    ordersApi.getOrder.mockResolvedValueOnce({
      id: 'ord-unpaid',
      orderNumber: 'ORD-UNPAID-1',
      status: 'PaymentFailed',
      paymentStatus: 'Failed',
      totalAmount: 1000
    });

    render(
      <MemoryRouter initialEntries={['/order-confirmation/ord-unpaid']}>
        <Routes>
          <Route path="/order-confirmation/:orderId" element={<OrderConfirmationPage />} />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByText('Payment Not Completed')).toBeInTheDocument();
    expect(screen.queryByText('Order Confirmed!')).not.toBeInTheDocument();
  });

  it('AdminOrdersPage displays refund breakdown, history, and submits partial refund', async () => {
    const sampleOrder = {
      id: 'ord-99',
      orderNumber: 'ORD-99',
      customerName: 'Priya Sharma',
      customerEmail: 'priya@nexcart.com',
      createdAt: '2026-12-10T10:00:00Z',
      status: 'Confirmed',
      paymentStatus: 'PartialRefund',
      refundStatus: 'PartialRefund',
      totalAmount: 2000,
      refundedAmount: 500,
      remainingRefundableAmount: 1500,
      payments: [
        {
          id: 'pay-1',
          originalAmount: 2000,
          refundedAmount: 500,
          remainingRefundableAmount: 1500,
          status: 'PartialRefund'
        }
      ],
      refunds: [
        {
          id: 'rf-1',
          razorpayRefundId: 'rfnd_live_0001',
          amount: 500,
          status: 'Processed',
          reason: 'Partial damage',
          restocked: false,
          createdAt: '2026-12-10T11:00:00Z'
        }
      ]
    };

    adminApi.getOrders.mockResolvedValue({
      items: [sampleOrder],
      page: 1,
      totalPages: 1
    });
    adminApi.refundOrder.mockResolvedValueOnce({
      ...sampleOrder,
      paymentStatus: 'Refunded',
      refundStatus: 'FullyRefunded',
      status: 'Refunded',
      refundedAmount: 2000,
      remainingRefundableAmount: 0,
      refunds: [
        ...sampleOrder.refunds,
        {
          id: 'rf-2',
          razorpayRefundId: 'rfnd_live_0002',
          amount: 1500,
          status: 'Processed',
          reason: 'Admin initiated refund',
          restocked: false,
          createdAt: '2026-12-10T12:00:00Z'
        }
      ]
    });

    render(
      <MemoryRouter>
        <ToastProvider>
          <AdminOrdersPage />
        </ToastProvider>
      </MemoryRouter>
    );

    const manageBtn = await screen.findByRole('button', { name: 'Manage' });
    fireEvent.click(manageBtn);

    expect(await screen.findByText('Refund Management')).toBeInTheDocument();
    expect(screen.getByText('Refund Status: PartialRefund')).toBeInTheDocument();
    expect(screen.getByText('rfnd_live_0001')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Issue Refund/i }));

    await waitFor(() => {
      expect(adminApi.refundOrder).toHaveBeenCalledWith(
        'ord-99',
        expect.objectContaining({
          amount: 1500,
          restockItems: false
        })
      );
    });
    expect(await screen.findByText('rfnd_live_0002')).toBeInTheDocument();
  });
});

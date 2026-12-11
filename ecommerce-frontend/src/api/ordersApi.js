import axiosClient from './axiosClient';

export const ordersApi = {
  checkout: (data) => axiosClient.post('/orders/checkout', data).then((r) => r.data),
  getMyOrders: (params) => axiosClient.get('/orders', { params }).then((r) => r.data),
  getOrder: (id) => axiosClient.get(`/orders/${id}`).then((r) => r.data),
  trackOrder: (orderNumber) => axiosClient.get(`/orders/track/${orderNumber}`).then((r) => r.data),
  cancelOrder: (id, reason, idempotencyKey = undefined) =>
    axiosClient.post(`/orders/${id}/cancel`, { reason, idempotencyKey }).then((r) => r.data),
  getAddresses: () => axiosClient.get('/addresses').then((r) => r.data),
  createAddress: (data) => axiosClient.post('/addresses', data).then((r) => r.data),
  updateAddress: (id, data) => axiosClient.put(`/addresses/${id}`, data).then((r) => r.data),
  deleteAddress: (id) => axiosClient.delete(`/addresses/${id}`),
  validateCoupon: (code, orderSubtotal) =>
    axiosClient.post('/coupons/validate', { code, orderSubtotal }).then((r) => r.data)
};

export const paymentsApi = {
  createRazorpayOrder: (orderId) =>
    axiosClient.post('/payments/razorpay/create-order', { orderId }).then((r) => r.data),
  verifyPayment: (data) => axiosClient.post('/payments/razorpay/verify', data).then((r) => r.data),
  recordFailure: (data) => axiosClient.post('/payments/razorpay/failure', data).then((r) => r.data),
  mockComplete: (razorpayOrderId) =>
    axiosClient.post('/payments/razorpay/mock-complete', { razorpayOrderId }).then((r) => r.data)
};

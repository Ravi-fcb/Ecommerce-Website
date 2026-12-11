import axiosClient from './axiosClient';

export const adminApi = {
  getAnalytics: () => axiosClient.get('/admin/dashboard/analytics').then((r) => r.data),
  getSalesReport: (params) =>
    axiosClient.get('/admin/dashboard/sales-report', { params }).then((r) => r.data),

  getProducts: (params) => axiosClient.get('/admin/products', { params }).then((r) => r.data),
  createProduct: (data) => axiosClient.post('/admin/products', data).then((r) => r.data),
  updateProduct: (id, data) => axiosClient.put(`/admin/products/${id}`, data).then((r) => r.data),
  deleteProduct: (id) => axiosClient.delete(`/admin/products/${id}`),
  uploadProductImage: (id, file) => {
    const formData = new FormData();
    formData.append('file', file);
    return axiosClient
      .post(`/admin/products/${id}/image`, formData, {
        headers: { 'Content-Type': 'multipart/form-data' }
      })
      .then((r) => r.data);
  },
  uploadStandaloneImage: (file) => {
    const formData = new FormData();
    formData.append('file', file);
    return axiosClient
      .post('/admin/products/upload-image', formData, {
        headers: { 'Content-Type': 'multipart/form-data' }
      })
      .then((r) => r.data);
  },

  getCategories: () => axiosClient.get('/admin/categories').then((r) => r.data),
  createCategory: (data) => axiosClient.post('/admin/categories', data).then((r) => r.data),
  updateCategory: (id, data) => axiosClient.put(`/admin/categories/${id}`, data).then((r) => r.data),
  deleteCategory: (id) => axiosClient.delete(`/admin/categories/${id}`),

  getInventory: (params) => axiosClient.get('/admin/inventory', { params }).then((r) => r.data),
  getLowStock: () => axiosClient.get('/admin/inventory/low-stock').then((r) => r.data),
  updateStock: (productId, data) =>
    axiosClient.patch(`/admin/inventory/${productId}`, data).then((r) => r.data),

  getOrders: (params) => axiosClient.get('/admin/orders', { params }).then((r) => r.data),
  getOrder: (id) => axiosClient.get(`/admin/orders/${id}`).then((r) => r.data),
  updateOrderStatus: (id, data) =>
    axiosClient.patch(`/admin/orders/${id}/status`, data).then((r) => r.data),
  refundOrder: (id, data) => axiosClient.post(`/admin/orders/${id}/refund`, data).then((r) => r.data),

  getCustomers: (params) => axiosClient.get('/admin/customers', { params }).then((r) => r.data),
  toggleCustomerStatus: (id) =>
    axiosClient.patch(`/admin/customers/${id}/toggle-status`).then((r) => r.data),

  getCoupons: () => axiosClient.get('/admin/coupons').then((r) => r.data),
  createCoupon: (data) => axiosClient.post('/admin/coupons', data).then((r) => r.data),
  updateCoupon: (id, data) => axiosClient.put(`/admin/coupons/${id}`, data).then((r) => r.data),
  deleteCoupon: (id) => axiosClient.delete(`/admin/coupons/${id}`),

  getReviews: (params) => axiosClient.get('/admin/reviews', { params }).then((r) => r.data),
  moderateReview: (id, data) =>
    axiosClient.patch(`/admin/reviews/${id}/moderate`, data).then((r) => r.data),
  deleteReview: (id) => axiosClient.delete(`/admin/reviews/${id}`)
};

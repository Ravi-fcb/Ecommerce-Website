import axiosClient from './axiosClient';

export const productsApi = {
  getProducts: (params) => axiosClient.get('/products', { params }).then((r) => r.data),
  getProduct: (idOrSlug) => axiosClient.get(`/products/${idOrSlug}`).then((r) => r.data),
  getCategories: () => axiosClient.get('/categories').then((r) => r.data),
  getReviews: (productId) => axiosClient.get(`/products/${productId}/reviews`).then((r) => r.data),
  createReview: (productId, data) =>
    axiosClient.post(`/products/${productId}/reviews`, data).then((r) => r.data),
  deleteReview: (reviewId) => axiosClient.delete(`/reviews/${reviewId}`)
};

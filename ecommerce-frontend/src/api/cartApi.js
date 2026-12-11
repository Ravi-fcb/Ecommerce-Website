import axiosClient from './axiosClient';

export const cartApi = {
  getCart: () => axiosClient.get('/cart').then((r) => r.data),
  addItem: (productId, quantity = 1) =>
    axiosClient.post('/cart/items', { productId, quantity }).then((r) => r.data),
  updateItem: (itemId, quantity) =>
    axiosClient.put(`/cart/items/${itemId}`, { quantity }).then((r) => r.data),
  removeItem: (itemId) => axiosClient.delete(`/cart/items/${itemId}`).then((r) => r.data),
  clearCart: () => axiosClient.delete('/cart'),
  applyCoupon: (code) => axiosClient.post('/cart/apply-coupon', { code }).then((r) => r.data),
  removeCoupon: () => axiosClient.delete('/cart/remove-coupon').then((r) => r.data)
};

export const wishlistApi = {
  getWishlist: () => axiosClient.get('/wishlist').then((r) => r.data),
  addItem: (productId) => axiosClient.post(`/wishlist/items/${productId}`).then((r) => r.data),
  removeItem: (productId) => axiosClient.delete(`/wishlist/items/${productId}`).then((r) => r.data),
  moveToCart: (productId) =>
    axiosClient.post(`/wishlist/items/${productId}/move-to-cart`).then((r) => r.data)
};

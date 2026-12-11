import { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { cartApi, wishlistApi } from '../api/cartApi';
import { useAuth } from './AuthContext';

const CartContext = createContext(null);

export function CartProvider({ children }) {
  const { isAuthenticated, isAdmin } = useAuth();
  const [cart, setCart] = useState(null);
  const [wishlist, setWishlist] = useState(null);
  const [cartLoading, setCartLoading] = useState(false);

  const refreshCart = useCallback(async () => {
    if (!isAuthenticated || isAdmin) {
      setCart(null);
      setWishlist(null);
      return;
    }
    setCartLoading(true);
    try {
      const [cartData, wishlistData] = await Promise.all([
        cartApi.getCart(),
        wishlistApi.getWishlist()
      ]);
      setCart(cartData);
      setWishlist(wishlistData);
    } catch {
      // Ignore if token expired
    } finally {
      setCartLoading(false);
    }
  }, [isAuthenticated, isAdmin]);

  useEffect(() => {
    refreshCart();
  }, [refreshCart]);

  const addToCart = async (productId, quantity = 1) => {
    const updated = await cartApi.addItem(productId, quantity);
    setCart(updated);
    return updated;
  };

  const updateCartItem = async (itemId, quantity) => {
    const updated = await cartApi.updateItem(itemId, quantity);
    setCart(updated);
    return updated;
  };

  const removeCartItem = async (itemId) => {
    const updated = await cartApi.removeItem(itemId);
    setCart(updated);
    return updated;
  };

  const applyCoupon = async (code) => {
    const updated = await cartApi.applyCoupon(code);
    setCart(updated);
    return updated;
  };

  const removeCoupon = async () => {
    const updated = await cartApi.removeCoupon();
    setCart(updated);
    return updated;
  };

  const toggleWishlist = async (productId) => {
    const exists = wishlist?.items?.some((i) => i.productId === productId);
    const updated = exists
      ? await wishlistApi.removeItem(productId)
      : await wishlistApi.addItem(productId);
    setWishlist(updated);
    return !exists;
  };

  const moveToCart = async (productId) => {
    const updatedCart = await wishlistApi.moveToCart(productId);
    setCart(updatedCart);
    const updatedWishlist = await wishlistApi.getWishlist();
    setWishlist(updatedWishlist);
  };

  const isInWishlist = (productId) =>
    Boolean(wishlist?.items?.some((i) => i.productId === productId));

  return (
    <CartContext.Provider
      value={{
        cart,
        wishlist,
        cartLoading,
        cartCount: cart?.totalItems || 0,
        wishlistCount: wishlist?.items?.length || 0,
        refreshCart,
        addToCart,
        updateCartItem,
        removeCartItem,
        applyCoupon,
        removeCoupon,
        toggleWishlist,
        moveToCart,
        isInWishlist
      }}
    >
      {children}
    </CartContext.Provider>
  );
}

export const useCart = () => useContext(CartContext);

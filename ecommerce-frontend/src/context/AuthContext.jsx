import { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { authApi } from '../api/authApi';

const AuthContext = createContext(null);

export function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [loading, setLoading] = useState(true);

  const syncUser = useCallback(async () => {
    try {
      // Remove any legacy localStorage tokens from older client builds
      localStorage.removeItem('nexcart_token');
      localStorage.removeItem('nexcart_user');
      const me = await authApi.getMe();
      setUser(me);
    } catch {
      setUser(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    syncUser();
  }, [syncUser]);

  useEffect(() => {
    const handleUnauthorized = () => setUser(null);
    window.addEventListener('nexcart:unauthorized', handleUnauthorized);
    return () => window.removeEventListener('nexcart:unauthorized', handleUnauthorized);
  }, []);

  const setSession = (authResponse) => {
    setUser(authResponse.user);
    return authResponse.user;
  };

  const login = async (credentials) => {
    const res = await authApi.login(credentials);
    return setSession(res);
  };

  const adminLogin = async (credentials) => {
    const res = await authApi.adminLogin(credentials);
    return setSession(res);
  };

  const register = async (payload) => {
    const res = await authApi.register(payload);
    return setSession(res);
  };

  const logout = async () => {
    try {
      await authApi.logout();
    } catch {
      // Clear local session state even if network logout fails
    } finally {
      setUser(null);
    }
  };

  const updateUser = (updatedUser) => {
    setUser(updatedUser);
  };

  return (
    <AuthContext.Provider
      value={{
        user,
        loading,
        isAuthenticated: Boolean(user),
        isAdmin: user?.role === 'Admin',
        login,
        adminLogin,
        register,
        logout,
        updateUser,
        syncUser
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export const useAuth = () => useContext(AuthContext);

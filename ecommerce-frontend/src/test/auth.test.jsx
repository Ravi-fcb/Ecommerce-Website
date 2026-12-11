import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { AuthProvider } from '../context/AuthContext';
import { ToastProvider } from '../context/ToastContext';
import LoginPage from '../pages/customer/LoginPage';
import ProtectedRoute from '../components/common/ProtectedRoute';
import { authApi } from '../api/authApi';

vi.mock('../api/authApi', () => ({
  authApi: {
    getMe: vi.fn(),
    login: vi.fn(),
    adminLogin: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    getCsrf: vi.fn(),
    refresh: vi.fn()
  }
}));

describe('Authentication UI & Protected Routes', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    localStorage.clear();
  });

  it('shows loading state, error toast on invalid login, and succeeds without storing JWT in localStorage', async () => {
    authApi.getMe.mockRejectedValueOnce(new Error('Unauthorized'));
    authApi.login
      .mockRejectedValueOnce({ response: { data: { message: 'Invalid email or password.' } } })
      .mockImplementationOnce(
        () =>
          new Promise((resolve) =>
            setTimeout(
              () =>
                resolve({
                  token: 'secret_jwt_should_not_be_in_localstorage',
                  user: { id: 'u1', fullName: 'Priya Sharma', email: 'customer@nexcart.com', role: 'Customer' }
                }),
              30
            )
          )
      );

    render(
      <MemoryRouter initialEntries={['/login']}>
        <ToastProvider>
          <AuthProvider>
            <Routes>
              <Route path="/login" element={<LoginPage />} />
              <Route path="/" element={<div>Storefront Home</div>} />
            </Routes>
          </AuthProvider>
        </ToastProvider>
      </MemoryRouter>
    );

    const emailInput = await screen.findByPlaceholderText('you@example.com');
    const passwordInput = screen.getByPlaceholderText('••••••••');

    fireEvent.change(emailInput, { target: { value: 'customer@nexcart.com' } });
    fireEvent.change(passwordInput, { target: { value: 'WrongPass1' } });
    fireEvent.click(screen.getByRole('button', { name: /sign in/i }));

    expect(await screen.findByText('Invalid email or password.')).toBeInTheDocument();

    fireEvent.change(passwordInput, { target: { value: 'Customer@123' } });
    fireEvent.click(screen.getByRole('button', { name: /sign in/i }));

    expect(screen.getByRole('button', { name: /signing in/i })).toBeDisabled();
    expect(await screen.findByText('Storefront Home')).toBeInTheDocument();

    expect(localStorage.getItem('nexcart_token')).toBeNull();
    expect(localStorage.getItem('nexcart_user')).toBeNull();
  });

  it('redirects unauthenticated users and blocks non-admins from admin routes', async () => {
    authApi.getMe.mockResolvedValueOnce({
      id: 'u1',
      fullName: 'Regular Customer',
      email: 'cust@nexcart.com',
      role: 'Customer'
    });

    render(
      <MemoryRouter initialEntries={['/admin']}>
        <ToastProvider>
          <AuthProvider>
            <Routes>
              <Route path="/" element={<div>Public Home</div>} />
              <Route path="/admin/login" element={<div>Admin Login</div>} />
              <Route
                path="/admin"
                element={
                  <ProtectedRoute requireAdmin>
                    <div>Admin Dashboard</div>
                  </ProtectedRoute>
                }
              />
            </Routes>
          </AuthProvider>
        </ToastProvider>
      </MemoryRouter>
    );

    await waitFor(() => {
      expect(screen.getByText('Public Home')).toBeInTheDocument();
    });
    expect(screen.queryByText('Admin Dashboard')).not.toBeInTheDocument();
  });
});

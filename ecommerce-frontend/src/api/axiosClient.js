import axios from 'axios';

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || '/api';

const axiosClient = axios.create({
  baseURL: API_BASE_URL,
  withCredentials: true,
  xsrfCookieName: 'XSRF-TOKEN',
  xsrfHeaderName: 'X-XSRF-TOKEN',
  headers: {
    'Content-Type': 'application/json'
  }
});

function readCookie(name) {
  if (typeof document === 'undefined') return null;
  const match = document.cookie
    .split('; ')
    .find((row) => row.startsWith(`${name}=`));
  return match ? decodeURIComponent(match.split('=').slice(1).join('=')) : null;
}

axiosClient.interceptors.request.use(
  (config) => {
    const method = (config.method || 'get').toUpperCase();
    if (['POST', 'PUT', 'PATCH', 'DELETE'].includes(method)) {
      const xsrf = readCookie('XSRF-TOKEN');
      if (xsrf) {
        config.headers['X-XSRF-TOKEN'] = xsrf;
      }
    }
    return config;
  },
  (error) => Promise.reject(error)
);

let refreshPromise = null;

axiosClient.interceptors.response.use(
  (response) => response,
  async (error) => {
    const originalRequest = error.config;
    const status = error.response?.status;
    const url = originalRequest?.url || '';

    const isAuthEndpoint =
      url.includes('/auth/login') ||
      url.includes('/auth/admin/login') ||
      url.includes('/auth/register') ||
      url.includes('/auth/refresh') ||
      url.includes('/auth/logout');

    if (status === 401 && originalRequest && !originalRequest._retry && !isAuthEndpoint) {
      originalRequest._retry = true;
      try {
        if (!refreshPromise) {
          refreshPromise = axios
            .post(
              `${API_BASE_URL}/auth/refresh`,
              {},
              {
                withCredentials: true,
                headers: {
                  'X-XSRF-TOKEN': readCookie('XSRF-TOKEN') || ''
                }
              }
            )
            .finally(() => {
              refreshPromise = null;
            });
        }
        await refreshPromise;
        return axiosClient(originalRequest);
      } catch {
        if (typeof window !== 'undefined') {
          window.dispatchEvent(new Event('nexcart:unauthorized'));
        }
      }
    }

    return Promise.reject(error);
  }
);

export default axiosClient;

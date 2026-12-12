import axios from 'axios';

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || '/api').replace(/\/+$/, '');

const axiosClient = axios.create({
  baseURL: API_BASE_URL,
  withCredentials: true,
  xsrfCookieName: 'XSRF-TOKEN',
  xsrfHeaderName: 'X-XSRF-TOKEN',
  headers: {
    'Content-Type': 'application/json'
  }
});

let memoryCsrfToken = null;
let csrfPromise = null;

function readCookie(name) {
  if (typeof document === 'undefined') return null;
  const match = document.cookie
    .split('; ')
    .find((row) => row.startsWith(`${name}=`));
  return match ? decodeURIComponent(match.split('=').slice(1).join('=')) : null;
}

function captureCsrfFromResponse(response) {
  if (!response) return;
  const headerToken = response.headers?.['x-csrf-token'];
  const bodyToken = response.data?.csrfToken;
  const token = headerToken || bodyToken;
  if (token) {
    memoryCsrfToken = token;
  }
}

function getCsrfToken() {
  return memoryCsrfToken || readCookie('XSRF-TOKEN');
}

async function ensureCsrfToken() {
  const existing = getCsrfToken();
  if (existing) return existing;

  if (!csrfPromise) {
    csrfPromise = axios
      .get(`${API_BASE_URL}/auth/csrf`, { withCredentials: true })
      .then((res) => {
        captureCsrfFromResponse(res);
        return getCsrfToken();
      })
      .finally(() => {
        csrfPromise = null;
      });
  }
  return csrfPromise;
}

axiosClient.interceptors.request.use(
  async (config) => {
    const method = (config.method || 'get').toUpperCase();
    const url = config.url || '';
    const isCsrfExempt =
      url.includes('/auth/login') ||
      url.includes('/auth/admin/login') ||
      url.includes('/auth/register') ||
      url.includes('/auth/csrf');

    if (['POST', 'PUT', 'PATCH', 'DELETE'].includes(method)) {
      let xsrf = getCsrfToken();
      if (!xsrf && !isCsrfExempt) {
        try {
          xsrf = await ensureCsrfToken();
        } catch {
          // Proceed and let backend return appropriate auth/CSRF error
        }
      }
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
  (response) => {
    captureCsrfFromResponse(response);
    if ((response.config?.url || '').includes('/auth/logout')) {
      memoryCsrfToken = null;
    }
    return response;
  },
  async (error) => {
    captureCsrfFromResponse(error.response);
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
                  'X-XSRF-TOKEN': getCsrfToken() || ''
                }
              }
            )
            .then((res) => {
              captureCsrfFromResponse(res);
              return res;
            })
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

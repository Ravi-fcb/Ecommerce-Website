import axiosClient from './axiosClient';

export const authApi = {
  getCsrf: () => axiosClient.get('/auth/csrf').then((r) => r.data),
  register: (data) => axiosClient.post('/auth/register', data).then((r) => r.data),
  login: (data) => axiosClient.post('/auth/login', data).then((r) => r.data),
  adminLogin: (data) => axiosClient.post('/auth/admin/login', data).then((r) => r.data),
  refresh: () => axiosClient.post('/auth/refresh', {}).then((r) => r.data),
  logout: () => axiosClient.post('/auth/logout', {}).then((r) => r.data),
  getMe: () => axiosClient.get('/auth/me').then((r) => r.data),
  updateProfile: (data) => axiosClient.put('/profile', data).then((r) => r.data),
  changePassword: (data) => axiosClient.put('/profile/password', data).then((r) => r.data)
};

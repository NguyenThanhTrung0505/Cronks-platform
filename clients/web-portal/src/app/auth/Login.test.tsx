// @vitest-environment jsdom
import { StrictMode } from 'react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { Gateway } from '@/api/client'
import { accounts } from '@/mock/accounts'
import Login from '../Login'
import { GoogleCallback } from './Google'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  vi.unstubAllEnvs()
  sessionStorage.clear()
})
it('không có tài khoản thử và không chọn vai trò ngay cả khi còn biến môi trường cũ', async () => {
  vi.stubEnv('VITE_ENABLE_MOCK', 'true')
  const login = vi.fn().mockRejectedValue(new Error('Tài khoản hoặc mật khẩu không chính xác'))
  render(
    <MemoryRouter>
      <Login api={new Gateway()} onLogin={login} />
    </MemoryRouter>,
  )
  expect(screen.queryByText(/Dùng thử|Đăng nhập thử|Thiết lập Gmail|Admin|Nông dân/)).toBeNull()
  expect(screen.getByRole('button', { name: 'Đăng nhập bằng Google' })).toBeTruthy()
  const field = screen.getByLabelText('Email hoặc tên đăng nhập')
  fireEvent.change(field, { target: { value: 'a@example.com' } })
  fireEvent.change(screen.getByLabelText('Mật khẩu'), { target: { value: 'abc' } })
  fireEvent.click(screen.getByRole('button', { name: 'Đăng nhập' }))
  expect((await screen.findByRole('alert')).textContent).toContain('không chính xác')
  expect(login).toHaveBeenCalledWith('a@example.com', 'abc')
  fireEvent.click(screen.getByRole('button', { name: 'Quên mật khẩu?' }))
  expect(screen.getByDisplayValue('a@example.com')).toBeTruthy()
  fireEvent.click(screen.getByRole('button', { name: 'Về đăng nhập' }))
  fireEvent.click(screen.getByRole('button', { name: 'Đăng ký ngay' }))
  expect(screen.getByRole('heading', { name: 'Tạo tài khoản' })).toBeTruthy()
  expect(screen.queryByText(/Mã thử|Điền mã/)).toBeNull()
})
it('xác nhận Google đúng một lần trong StrictMode và dùng hồ sơ máy chủ', async () => {
  sessionStorage.setItem(
    'cronks.oauth.started',
    JSON.stringify({ at: Date.now(), next: '/market/orders' }),
  )
  const req = vi
    .fn<typeof fetch>()
    .mockResolvedValueOnce(Response.json({ data: { accessToken: 'a' } }))
    .mockResolvedValueOnce(Response.json({ data: accounts[0] }))
  vi.stubGlobal('fetch', req)
  const onLogin = vi.fn()
  render(
    <StrictMode>
      <MemoryRouter initialEntries={['/auth/callback?status=success']}>
        <GoogleCallback api={new Gateway('/api/v1')} onLogin={onLogin} />
      </MemoryRouter>
    </StrictMode>,
  )
  await waitFor(() => expect(onLogin).toHaveBeenCalledWith(accounts[0], '/market/orders'))
  expect(req.mock.calls.map(([url]) => url)).toEqual([
    '/api/v1/auth/web/refresh',
    '/api/v1/auth/me',
  ])
  expect(new Headers(req.mock.calls[0][1]?.headers).get('X-Cronks-Web')).toBe('1')
  expect(sessionStorage.getItem('cronks.oauth.started')).toBeNull()
})
it('không nhận callback thiếu phiên đăng nhập Google', async () => {
  const req = vi.fn(),
    onLogin = vi.fn()
  vi.stubGlobal('fetch', req)
  render(
    <MemoryRouter initialEntries={['/auth/callback?status=success']}>
      <Routes>
        <Route
          path="/auth/callback"
          element={<GoogleCallback api={new Gateway()} onLogin={onLogin} />}
        />
        <Route path="/login" element={<p>Đã trở lại trang đăng nhập</p>} />
      </Routes>
    </MemoryRouter>,
  )
  await screen.findByText('Đã trở lại trang đăng nhập')
  expect(onLogin).not.toHaveBeenCalled()
  expect(req).not.toHaveBeenCalled()
})

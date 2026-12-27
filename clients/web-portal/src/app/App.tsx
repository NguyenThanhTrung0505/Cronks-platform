import { lazy, Suspense, useEffect, useState } from 'react'
import { Navigate, useLocation, Route, Routes } from 'react-router-dom'
import { toast } from 'sonner'
import { Gateway } from '@/api/client'
import { Notice } from '@/components/common'
import { Help } from '@/features/Help'
import { activeUser, help, allowed, knownPath, home, pages, returnTo, type User } from './access'
import Login from './Login'
import PendingPage from './PendingPage'
import { GoogleCallback } from './auth/Google'
import Shell from './Shell'

const PlayerFarm = lazy(() => import('@/features/player/PlayerFarm'))
const SensorPage = lazy(() => import('@/features/sensors/SensorPage'))
// Web sessions require a same-origin proxy, including with a legacy .env.local.
const api = new Gateway('/api/v1')
const marker = 'cronks.web.authenticated'
function mark(active: boolean) {
  try {
    if (active) sessionStorage.setItem(marker, '1')
    else sessionStorage.removeItem(marker)
  } catch {
    /* Private browsing may disable tab storage. */
  }
}
async function restore() {
  try {
    if (window.location.pathname !== '/auth/callback' && sessionStorage.getItem(marker) === '1')
      return await api.resume()
  } catch {
    mark(false)
  }
}
const initial = await restore()
const pending = (
  <p className="notice" role="status">
    Đang tải…
  </p>
)

export default function App() {
  const location = useLocation()
  // A manual logout must not turn the last private URL into the next user's destination.
  const [signedOutAt, setSignedOutAt] = useState<string>()
  const [{ user, oauth }, setSession] = useState<{
    user?: User
    oauth?: { key: string; to: string }
  }>({ user: initial })
  const path = location.pathname.replace(/\/+$/, '') || '/'
  const target = new URLSearchParams(location.search).get('next')
  const authenticated = activeUser(user)
  const title =
    path === '/login' ? 'Đăng nhập' : knownPath(path) ? pages[path][0] : 'Cổng nông trại'
  useEffect(() => {
    document.title = title + ' · Cronks'
    window.scrollTo(0, 0)
  }, [title, path])
  function logout() {
    mark(false)
    toast.dismiss()
    void api.logout().catch(() => toast.error('Gateway chưa xác nhận đăng xuất. Hãy thử lại.'))
    setSignedOutAt(location.key)
    setSession({})
  }
  async function login(id: string, password: string) {
    const account = await api.login(id, password)
    if (!activeUser(account)) throw new Error('Tài khoản không có quyền truy cập.')
    mark(true)
    setSession({ user: account })
  }
  function privateRoute() {
    if (!authenticated)
      return (
        <Navigate
          replace
          to={
            location.key === signedOutAt
              ? '/login'
              : '/login?next=' + encodeURIComponent(path + location.search)
          }
        />
      )
    if (!knownPath(path) || !allowed(user, path))
      return (
        <Notice title="403 · Không có quyền truy cập">
          Trang này nằm ngoài phạm vi tài khoản của bạn.
        </Notice>
      )
    if (path === '/dashboard')
      return <Navigate to={'/dashboard/sensors' + location.search} replace />
    return (
      <Shell user={user} demo={false} onLogout={logout}>
        <Suspense fallback={pending}>
          {path === help[user.role] ? (
            <Help role={user.role} />
          ) : path === '/dashboard/sensors' ? (
            <SensorPage key={user.id} user={user} api={api} onExpired={logout} />
          ) : path === '/market' ? (
            <PlayerFarm key={user.id} user={user} api={api} onExpired={logout} />
          ) : (
            <PendingPage user={user} path={path} />
          )}
        </Suspense>
      </Shell>
    )
  }
  return (
    <Routes>
      <Route
        path="/"
        element={<Navigate replace to={authenticated ? home[user.role] : '/login'} />}
      />
      <Route
        path="/auth/callback"
        element={
          authenticated ? (
            <Navigate replace to={oauth?.key === location.key ? oauth.to : home[user.role]} />
          ) : (
            <GoogleCallback
              api={api}
              onLogin={(user, to) => {
                mark(true)
                setSession({ user, oauth: { key: location.key, to } })
              }}
            />
          )
        }
      />
      <Route
        path="/login"
        element={
          authenticated ? (
            <Navigate replace to={returnTo(target, user.role)} />
          ) : (
            <Login api={api} onLogin={login} />
          )
        }
      />
      <Route
        path="*"
        element={
          knownPath(path) ? (
            privateRoute()
          ) : (
            <Notice title="404 · Không tìm thấy trang">
              Đường dẫn không tồn tại hoặc đã thay đổi.
            </Notice>
          )
        }
      />
    </Routes>
  )
}

import { useState, type FormEvent } from 'react'
import { Mail } from 'lucide-react'
import { Brand } from '@/components/common'
import { Button } from '@/components/ui/button'
import { Password } from './auth/Fields'
import { EmailFlow, type Mode } from './auth/EmailFlow'
import { GoogleButton } from './auth/Google'
import type { Gateway } from '@/api/client'
import './auth/auth.css'
export default function Login({
  api,
  onLogin,
}: {
  api: Gateway
  onLogin: (identifier: string, password: string) => Promise<void>
}) {
  const [flow, setFlow] = useState<{ mode: Mode; email: string }>()
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [last, setLast] = useState('')
  function begin(mode: Mode) {
    setFlow({ mode, email: mode === 'forgot' && last.includes('@') ? last : '' })
    setError('')
  }
  async function login(ev: FormEvent<HTMLFormElement>) {
    ev.preventDefault()
    if (busy) return
    const data = new FormData(ev.currentTarget)
    setBusy(true)
    setError('')
    try {
      await onLogin(last.trim(), String(data.get('password') || ''))
    } catch (e) {
      setError((e as Error).message)
      setBusy(false)
    }
  }
  return (
    <main className="login">
      <div className="land">
        <Brand />
        <div className="slogan">
          Trồng trong game,
          <br />
          <em>thu hoạch ngoài đời.</em>
        </div>
      </div>
      <div className="login-right">
        <div className="login-box">
          {flow ? (
            <EmailFlow
              mode={flow.mode}
              api={api}
              initialEmail={flow.email}
              onExit={(email) => {
                setFlow(undefined)
                if (email) setLast(email)
              }}
            />
          ) : (
            <>
              <h1>Chào mừng trở lại</h1>
              <form onSubmit={login} className="profile-login">
                <fieldset disabled={busy}>
                  <GoogleButton url={api.googleUrl} />
                  <div className="auth-or">hoặc</div>
                  <label>
                    Email hoặc tên đăng nhập
                    <span className="input-icon">
                      <Mail />
                      <input
                        type="text"
                        autoComplete="username"
                        autoCapitalize="none"
                        spellCheck={false}
                        name="email"
                        value={last}
                        onChange={(e) => {
                          setLast(e.target.value)
                          setError('')
                        }}
                        placeholder="ban@gmail.com"
                        required
                        maxLength={254}
                      />
                    </span>
                  </label>
                  <Password
                    name="password"
                    label="Mật khẩu"
                    hint="Nhập mật khẩu"
                    onChange={() => setError('')}
                    action={
                      <button type="button" className="text-link" onClick={() => begin('forgot')}>
                        Quên mật khẩu?
                      </button>
                    }
                  />
                  {error && (
                    <p className="auth-alert" role="alert">
                      {error}
                    </p>
                  )}
                  <Button type="submit" className="w-full h-13">
                    {busy ? 'Đang xác minh…' : 'Đăng nhập'}
                  </Button>
                </fieldset>
              </form>
              <div className="login-foot">
                <span>
                  Chưa có tài khoản?{' '}
                  <button
                    type="button"
                    className="text-link"
                    disabled={busy}
                    onClick={() => begin('register')}
                  >
                    Đăng ký ngay
                  </button>
                </span>
              </div>
            </>
          )}
        </div>
      </div>
    </main>
  )
}

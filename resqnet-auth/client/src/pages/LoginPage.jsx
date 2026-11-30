import { Link, useNavigate } from 'react-router-dom';
import { useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { dashboardPath } from '../utils/routes';

export default function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const [form, setForm] = useState({ email: '', password: '', rememberMe: false });
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const finishLogin = user => navigate(dashboardPath(user.role), { replace: true });
  const submit = async e => {
    e.preventDefault();
    setError('');
    setBusy(true);
    try {
      const user = await login(form);
      finishLogin(user);
    } catch (err) {
      setError(err.response?.data?.message || 'Unable to sign in.');
    } finally {
      setBusy(false);
    }
  };


  return <AuthLayout eyebrow="WELCOME BACK" title="Sign in to your workspace" subtitle="Connect with the opportunities and people moving careers forward.">
    <form onSubmit={submit} className="auth-form">
      <Field label="Email address" type="email" value={form.email} onChange={v => setForm({ ...form, email: v })} placeholder="you@example.com" />
      <Field label="Password" type="password" value={form.password} onChange={v => setForm({ ...form, password: v })} placeholder="Enter your password" />
      <div className="form-row">
        <label className="check"><input type="checkbox" checked={form.rememberMe} onChange={e => setForm({ ...form, rememberMe: e.target.checked })} /> Remember me</label>
        <Link to="/forgot-password">Forgot password?</Link>
      </div>
      {error && <div className="form-error" role="alert">{error}</div>}
      <button className="primary-button" disabled={busy}>{busy ? 'Signing in…' : 'Sign in'}</button>
      <p className="auth-footer">New to RESQNET? <Link to="/signup">Create an account</Link></p>
    </form>
  </AuthLayout>;
}



function Field({ label, type, value, onChange, placeholder }) { const [show, setShow] = useState(false); const actual = type === 'password' && show ? 'text' : type; return <label className="field"><span>{label}</span><div className="input-wrap"><input required type={actual} value={value} onChange={e => onChange(e.target.value)} placeholder={placeholder} />{type === 'password' && <button type="button" className="show-password" onClick={() => setShow(!show)}>{show ? 'Hide' : 'Show'}</button>}</div></label>; }
export function AuthLayout({ eyebrow, title, subtitle, children }) { return <main className="auth-shell"><section className="auth-visual"><div className="brand"><span className="brand-mark">R</span><strong>RESQNET</strong></div><div className="visual-copy"><span className="pill">CAREER INTELLIGENCE PLATFORM</span><h2>Find the work that fits your future.</h2><p>AI-powered resume intelligence connecting ambitious candidates with teams building what is next.</p></div><div className="visual-footer">Secure access · Built for modern careers</div></section><section className="auth-panel"><div className="auth-card"><span className="eyebrow">{eyebrow}</span><h1>{title}</h1><p className="subtitle">{subtitle}</p>{children}</div></section></main>; }

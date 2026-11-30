import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { AuthLayout } from './LoginPage';
import { dashboardPath } from '../utils/routes';

export default function SignupPage() {
  const { register } = useAuth();
  const navigate = useNavigate();
  const [form, setForm] = useState({ fullName: '', email: '', password: '', confirmPassword: '', role: 'candidate', termsAccepted: false });
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const update = (key, value) => setForm({ ...form, [key]: value });
  const finishSignup = user => navigate(dashboardPath(user.role), { replace: true });

  const submit = async e => {
    e.preventDefault();
    setError('');
    if (form.password !== form.confirmPassword) return setError('Passwords do not match.');
    if (!form.termsAccepted) return setError('Accept the terms to continue.');
    setBusy(true);
    try {
      finishSignup(await register(form));
    } catch (err) {
      setError(err.response?.data?.message || 'Unable to create your account.');
    } finally {
      setBusy(false);
    }
  };


  return <AuthLayout eyebrow="GET STARTED" title="Create your RESQNET account" subtitle="Choose your path and let intelligent matching do the busywork.">
    <form onSubmit={submit} className="auth-form">
      <label className="field"><span>Full name</span><input required minLength="2" maxLength="120" value={form.fullName} onChange={e => update('fullName', e.target.value)} placeholder="Your full name" /></label>
      <label className="field"><span>Account type</span><div className="role-grid">
        <button type="button" className={form.role === 'candidate' ? 'role-option selected' : 'role-option'} aria-pressed={form.role === 'candidate'} onClick={() => update('role', 'candidate')}><b>Candidate</b><small>Find your next role</small></button>
        <button type="button" className={form.role === 'recruiter' ? 'role-option selected' : 'role-option'} aria-pressed={form.role === 'recruiter'} onClick={() => update('role', 'recruiter')}><b>Recruiter</b><small>Build your team</small></button>
      </div></label>
      <label className="field"><span>Email address</span><input required type="email" value={form.email} onChange={e => update('email', e.target.value)} placeholder="you@example.com" /></label>
      <label className="field"><span>Password</span><input required type="password" minLength="8" pattern="(?=.*[a-z])(?=.*[A-Z])(?=.*[0-9])(?=.*[^A-Za-z0-9]).{8,}" title="Use at least 8 characters with uppercase, lowercase, a number, and a special character." value={form.password} onChange={e => update('password', e.target.value)} placeholder="8+ characters, mixed case and symbol" /></label>
      <label className="field"><span>Confirm password</span><input required type="password" minLength="8" value={form.confirmPassword} onChange={e => update('confirmPassword', e.target.value)} placeholder="Repeat your password" /></label>
      <label className="check terms"><input type="checkbox" checked={form.termsAccepted} onChange={e => update('termsAccepted', e.target.checked)} /> I agree to the Terms of Service and Privacy Policy.</label>
      {error && <div className="form-error" role="alert">{error}</div>}
      <button className="primary-button" disabled={busy}>{busy ? 'Creating account…' : 'Create account'}</button>
      <p className="auth-footer">Already have an account? <Link to="/login">Sign in</Link></p>
    </form>
  </AuthLayout>;
}

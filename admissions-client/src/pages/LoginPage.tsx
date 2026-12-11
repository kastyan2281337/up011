import React, { useState } from 'react';
import { KeyRound, LogIn, MailCheck, RefreshCw } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { Link, useNavigate } from '../lib/router';
import { LoginChallenge } from '../types/api';

export function LoginPage() {
  const { login, verifyTwoFactor, resendTwoFactor } = useAuth();
  const navigate = useNavigate();

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [challenge, setChallenge] = useState<LoginChallenge | null>(null);
  const [code, setCode] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const navigateByRole = (role: string) => {
    if (role === 'Admin') navigate('/admin');
    else if (role === 'Officer') navigate('/officer');
    else navigate('/applicant/dashboard');
  };

  const handlePasswordStep = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const ch = await login(email.trim(), password);
      setChallenge(ch);
      setCode('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка входа.');
    } finally {
      setSubmitting(false);
    }
  };

  const handleVerifyStep = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!challenge) return;
    setError(null);
    setSubmitting(true);
    try {
      const user = await verifyTwoFactor(challenge.challengeToken, code.trim());
      navigateByRole(user.role);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Неверный код подтверждения.');
    } finally {
      setSubmitting(false);
    }
  };

  const handleResend = async () => {
    if (!challenge) return;
    setError(null);
    setSubmitting(true);
    try {
      const next = await resendTwoFactor(challenge.challengeToken);
      setChallenge(next);
      setCode('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось отправить код повторно.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="mx-auto max-w-md space-y-5">
      <div className="card p-6 sm:p-8">
        <div className="mb-6 flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-blue-50 text-blue-600">
            {challenge ? <MailCheck className="h-5 w-5" /> : <LogIn className="h-5 w-5" />}
          </div>
          <div>
            <h1 className="text-xl font-bold text-slate-900">
              {challenge ? 'Подтверждение входа (2FA)' : 'Вход в систему'}
            </h1>
            <p className="text-xs text-slate-500">
              {challenge
                ? `Введите 6-значный код, отправленный на ${challenge.email}`
                : 'Абитуриенты, приёмная комиссия и администраторы'}
            </p>
          </div>
        </div>

        {error && (
          <div className="mb-4 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
            {error}
          </div>
        )}

        {!challenge ? (
          <form onSubmit={handlePasswordStep} className="space-y-4">
            <div>
              <label className="label-text">Email</label>
              <input
                type="email"
                required
                className="input-field"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder="name@example.ru"
              />
            </div>
            <div>
              <label className="label-text">Пароль</label>
              <input
                type="password"
                required
                className="input-field"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
              />
            </div>
            <button type="submit" disabled={submitting} className="btn-primary w-full py-2.5">
              {submitting ? 'Проверка пароля и отправка кода...' : 'Продолжить (получить код на почту)'}
            </button>
          </form>
        ) : (
          <form onSubmit={handleVerifyStep} className="space-y-4">
            <div className="rounded-lg border border-blue-200 bg-blue-50 px-4 py-3 text-xs text-blue-900 space-y-1.5">
              <div className="font-semibold">{challenge.deliveryMethod}</div>
              <div>{challenge.message}</div>
              {challenge.devCodeHint && (
                <div className="flex items-center justify-between gap-2 pt-1 border-t border-blue-200/70">
                  <span>
                    Dev-код для проверки: <strong className="font-mono text-sm">{challenge.devCodeHint}</strong>
                  </span>
                  <button
                    type="button"
                    onClick={() => setCode(challenge.devCodeHint!)}
                    className="font-medium text-blue-700 underline"
                  >
                    Подставить
                  </button>
                </div>
              )}
            </div>

            <div>
              <label className="label-text">6-значный код из письма</label>
              <div className="relative">
                <input
                  type="text"
                  inputMode="numeric"
                  maxLength={6}
                  required
                  autoFocus
                  className="input-field pl-9 font-mono text-base tracking-[0.35em]"
                  value={code}
                  onChange={(e) => setCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
                  placeholder="000000"
                />
                <KeyRound className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
              </div>
            </div>

            <button type="submit" disabled={submitting || code.length !== 6} className="btn-primary w-full py-2.5">
              {submitting ? 'Проверка кода...' : 'Подтвердить и войти'}
            </button>

            <div className="flex items-center justify-between text-xs pt-1">
              <button
                type="button"
                onClick={() => {
                  setChallenge(null);
                  setCode('');
                  setError(null);
                }}
                className="text-slate-600 hover:underline"
              >
                ← Изменить email/пароль
              </button>
              <button
                type="button"
                disabled={submitting}
                onClick={() => void handleResend()}
                className="inline-flex items-center gap-1 text-blue-600 hover:underline"
              >
                <RefreshCw className="h-3 w-3" /> Отправить повторно
              </button>
            </div>
          </form>
        )}

        <p className="mt-5 text-center text-xs text-slate-500">
          Впервые поступаете?{' '}
          <Link to="/register" className="font-medium text-blue-600 hover:underline">
            Зарегистрировать абитуриента
          </Link>
        </p>
      </div>

      {!challenge && (
        <div className="card border-slate-200 bg-slate-50/70 p-4 text-xs text-slate-600">
          <div className="mb-2 font-semibold text-slate-800">Демонстрационные учётные записи (Seed в БД):</div>
          <div className="space-y-1.5">
            <div className="flex items-center justify-between gap-2">
              <span>Абитуриент: <code>ivanov@applicant.local</code> / <code>Applicant123!</code></span>
              <button
                type="button"
                onClick={() => {
                  setEmail('ivanov@applicant.local');
                  setPassword('Applicant123!');
                }}
                className="text-blue-600 hover:underline"
              >
                Подставить
              </button>
            </div>
            <div className="flex items-center justify-between gap-2">
              <span>Сотрудник: <code>officer@admissions.local</code> / <code>Officer123!</code></span>
              <button
                type="button"
                onClick={() => {
                  setEmail('officer@admissions.local');
                  setPassword('Officer123!');
                }}
                className="text-blue-600 hover:underline"
              >
                Подставить
              </button>
            </div>
            <div className="flex items-center justify-between gap-2">
              <span>Админ: <code>admin@admissions.local</code> / <code>Admin123!</code></span>
              <button
                type="button"
                onClick={() => {
                  setEmail('admin@admissions.local');
                  setPassword('Admin123!');
                }}
                className="text-blue-600 hover:underline"
              >
                Подставить
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

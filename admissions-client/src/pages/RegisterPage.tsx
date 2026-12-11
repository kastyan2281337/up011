import React, { useState } from 'react';
import { KeyRound, MailCheck, RefreshCw, UserPlus } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { Link, useNavigate } from '../lib/router';
import { LoginChallenge } from '../types/api';

export function RegisterPage() {
  const { register, verifyTwoFactor, resendTwoFactor } = useAuth();
  const navigate = useNavigate();

  const [form, setForm] = useState({
    lastName: '',
    firstName: '',
    middleName: '',
    email: '',
    phone: '',
    password: '',
    confirmPassword: '',
  });
  const [challenge, setChallenge] = useState<LoginChallenge | null>(null);
  const [code, setCode] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    if (form.password !== form.confirmPassword) {
      setError('Пароли не совпадают.');
      return;
    }

    setSubmitting(true);
    try {
      const ch = await register({
        email: form.email.trim(),
        password: form.password,
        lastName: form.lastName.trim(),
        firstName: form.firstName.trim(),
        middleName: form.middleName.trim() || undefined,
        phone: form.phone.trim() || undefined,
      });
      setChallenge(ch);
      setCode('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка регистрации.');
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
      await verifyTwoFactor(challenge.challengeToken, code.trim());
      navigate('/applicant/dashboard');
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
    <div className="mx-auto max-w-lg">
      <div className="card p-6 sm:p-8">
        <div className="mb-6 flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-blue-50 text-blue-600">
            {challenge ? <MailCheck className="h-5 w-5" /> : <UserPlus className="h-5 w-5" />}
          </div>
          <div>
            <h1 className="text-xl font-bold text-slate-900">
              {challenge ? 'Подтверждение почты (2FA)' : 'Регистрация абитуриента'}
            </h1>
            <p className="text-xs text-slate-500">
              {challenge
                ? `Введите 6-значный код, отправленный на ${challenge.email}`
                : 'Создание личного кабинета и подтверждение email для подачи заявления в СПО'}
            </p>
          </div>
        </div>

        {error && (
          <div className="mb-4 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
            {error}
          </div>
        )}

        {!challenge ? (
          <form onSubmit={handleSubmit} className="space-y-4">
            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label className="label-text">Фамилия *</label>
                <input
                  type="text"
                  required
                  className="input-field"
                  value={form.lastName}
                  onChange={(e) => setForm({ ...form, lastName: e.target.value })}
                  placeholder="Иванов"
                />
              </div>
              <div>
                <label className="label-text">Имя *</label>
                <input
                  type="text"
                  required
                  className="input-field"
                  value={form.firstName}
                  onChange={(e) => setForm({ ...form, firstName: e.target.value })}
                  placeholder="Артём"
                />
              </div>
            </div>

            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label className="label-text">Отчество</label>
                <input
                  type="text"
                  className="input-field"
                  value={form.middleName}
                  onChange={(e) => setForm({ ...form, middleName: e.target.value })}
                  placeholder="Дмитриевич"
                />
              </div>
              <div>
                <label className="label-text">Телефон</label>
                <input
                  type="tel"
                  className="input-field"
                  value={form.phone}
                  onChange={(e) => setForm({ ...form, phone: e.target.value })}
                  placeholder="+7 (900) 000-00-00"
                />
              </div>
            </div>

            <div>
              <label className="label-text">Электронная почта *</label>
              <input
                type="email"
                required
                className="input-field"
                value={form.email}
                onChange={(e) => setForm({ ...form, email: e.target.value })}
                placeholder="applicant@example.ru"
              />
            </div>

            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label className="label-text">Пароль (мин. 6 симв.) *</label>
                <input
                  type="password"
                  required
                  minLength={6}
                  className="input-field"
                  value={form.password}
                  onChange={(e) => setForm({ ...form, password: e.target.value })}
                />
              </div>
              <div>
                <label className="label-text">Подтверждение пароля *</label>
                <input
                  type="password"
                  required
                  minLength={6}
                  className="input-field"
                  value={form.confirmPassword}
                  onChange={(e) => setForm({ ...form, confirmPassword: e.target.value })}
                />
              </div>
            </div>

            <button type="submit" disabled={submitting} className="btn-primary w-full py-2.5">
              {submitting ? 'Отправка кода на почту...' : 'Зарегистрироваться (получить код)'}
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
              {submitting ? 'Проверка кода...' : 'Подтвердить почту и войти'}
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
                ← Вернуться к анкете регистрации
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
          Уже есть личный кабинет?{' '}
          <Link to="/login" className="font-medium text-blue-600 hover:underline">
            Войти в систему
          </Link>
        </p>
      </div>
    </div>
  );
}

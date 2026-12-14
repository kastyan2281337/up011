import React, { useState } from 'react';
import { LogIn } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { Link, useNavigate } from '../lib/router';

export function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const user = await login(email.trim(), password);
      if (user.role === 'Admin') navigate('/admin');
      else if (user.role === 'Officer') navigate('/officer');
      else navigate('/applicant/dashboard');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка входа.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="mx-auto max-w-md space-y-5">
      <div className="card p-6 sm:p-8">
        <div className="mb-6 flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-blue-50 text-blue-600">
            <LogIn className="h-5 w-5" />
          </div>
          <div>
            <h1 className="text-xl font-bold text-slate-900">Вход в систему</h1>
            <p className="text-xs text-slate-500">Абитуриенты, приёмная комиссия и администраторы (JWT на 24 часа)</p>
          </div>
        </div>

        {error && (
          <div className="mb-4 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
            {error}
          </div>
        )}

        <form onSubmit={handleSubmit} className="space-y-4">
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
            {submitting ? 'Выполняется вход...' : 'Войти'}
          </button>
        </form>

        <p className="mt-5 text-center text-xs text-slate-500">
          Впервые поступаете?{' '}
          <Link to="/register" className="font-medium text-blue-600 hover:underline">
            Зарегистрировать абитуриента
          </Link>
        </p>
      </div>

      <div className="card border-slate-200 bg-slate-50/70 p-4 text-xs text-slate-600">
        <div className="mb-2 font-semibold text-slate-800">Демонстрационные учётные записи (Seed в БД):</div>
        <div className="space-y-1.5">
          <div className="flex items-center justify-between gap-2">
            <span>Абитуриент (студент): <code>ivanov@applicant.local</code> / <code>Applicant123!</code></span>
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
    </div>
  );
}

import React, { useState } from 'react';
import { GraduationCap, KeyRound, LogOut, Menu, X } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { ROLE_LABELS } from '../lib/formatters';
import { Link, NavLink, useNavigate } from '../lib/router';

interface NavItem {
  to: string;
  label: string;
}

export function Layout({ children }: { children: React.ReactNode }) {
  const { user, logout, applyRoleToken } = useAuth();
  const navigate = useNavigate();
  const [mobileOpen, setMobileOpen] = useState(false);
  const [tokenModalOpen, setTokenModalOpen] = useState(false);
  const [roleTokenInput, setRoleTokenInput] = useState('');
  const [tokenError, setTokenError] = useState<string | null>(null);
  const [applyingToken, setApplyingToken] = useState(false);

  const navItems: NavItem[] = (() => {
    if (!user) {
      return [
        { to: '/', label: 'Главная' },
        { to: '/programs', label: 'Специальности СПО' },
      ];
    }
    if (user.role === 'Applicant') {
      return [
        { to: '/applicant/dashboard', label: 'Кабинет' },
        { to: '/applicant/profile', label: 'Анкета' },
        { to: '/programs', label: 'Специальности' },
        { to: '/applicant/documents', label: 'Документы' },
        { to: '/applicant/ocr', label: 'OCR-проверка' },
        { to: '/applicant/applications', label: 'Заявления' },
        { to: '/applicant/dormitory', label: 'Общежитие' },
      ];
    }
    if (user.role === 'Officer') {
      return [
        { to: '/officer', label: 'Приёмная комиссия' },
        { to: '/programs', label: 'Специальности' },
      ];
    }
    return [
      { to: '/admin', label: 'Администрирование' },
      { to: '/officer', label: 'Заявления' },
      { to: '/programs', label: 'Каталог СПО' },
    ];
  })();

  const handleLogout = async () => {
    await logout();
    setMobileOpen(false);
    navigate('/login');
  };

  const handleApplyToken = async (e: React.FormEvent) => {
    e.preventDefault();
    setTokenError(null);
    setApplyingToken(true);
    try {
      const updated = await applyRoleToken(roleTokenInput.trim());
      setTokenModalOpen(false);
      setRoleTokenInput('');
      if (updated.role === 'Admin') navigate('/admin');
      else if (updated.role === 'Officer') navigate('/officer');
      else navigate('/applicant/dashboard');
    } catch (err) {
      setTokenError(err instanceof Error ? err.message : 'Не удалось применить токен роли.');
    } finally {
      setApplyingToken(false);
    }
  };

  return (
    <div className="flex min-h-screen flex-col bg-slate-50">
      <header className="sticky top-0 z-30 border-b border-slate-200 bg-white/95 backdrop-blur">
        <div className="mx-auto flex max-w-7xl items-center justify-between gap-4 px-4 py-3 sm:px-6">
          <Link to="/" className="flex items-center gap-2.5">
            <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-blue-600 text-white shadow-sm">
              <GraduationCap className="h-5 w-5" />
            </div>
            <div>
              <span className="block text-sm font-semibold leading-tight text-slate-900">
                Электронная приёмная
              </span>
              <span className="block text-[11px] text-slate-500">Абитуриенты СПО (РФ)</span>
            </div>
          </Link>

          <nav className="hidden items-center gap-1 lg:flex">
            {navItems.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                className={({ isActive }) =>
                  `rounded-lg px-3 py-1.5 text-sm font-medium transition-colors ${
                    isActive
                      ? 'bg-blue-50 text-blue-700'
                      : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
                  }`
                }
              >
                {item.label}
              </NavLink>
            ))}
          </nav>

          <div className="hidden items-center gap-3 lg:flex">
            {user ? (
              <>
                <div className="text-right">
                  <div className="text-xs font-medium text-slate-900">{user.displayName}</div>
                  <div className="text-[11px] text-slate-500">{ROLE_LABELS[user.role]}</div>
                </div>
                <button
                  type="button"
                  onClick={() => setTokenModalOpen(true)}
                  className="btn-secondary py-1.5 text-xs"
                  title="Активировать токен роли"
                >
                  <KeyRound className="h-3.5 w-3.5" />
                  Токен роли
                </button>
                <button type="button" onClick={handleLogout} className="btn-secondary py-1.5 text-xs">
                  <LogOut className="h-3.5 w-3.5" />
                  Выйти
                </button>
              </>
            ) : (
              <>
                <Link to="/login" className="btn-secondary py-1.5">
                  Войти
                </Link>
                <Link to="/register" className="btn-primary py-1.5">
                  Подать заявление
                </Link>
              </>
            )}
          </div>

          <button
            type="button"
            onClick={() => setMobileOpen((v) => !v)}
            className="rounded-lg border border-slate-200 p-2 text-slate-600 hover:bg-slate-100 lg:hidden"
            aria-label="Меню"
          >
            {mobileOpen ? <X className="h-5 w-5" /> : <Menu className="h-5 w-5" />}
          </button>
        </div>

        {mobileOpen && (
          <div className="border-t border-slate-200 bg-white px-4 py-3 lg:hidden">
            <div className="flex flex-col gap-1">
              {navItems.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  onClick={() => setMobileOpen(false)}
                  className={({ isActive }) =>
                    `rounded-lg px-3 py-2 text-sm font-medium ${
                      isActive ? 'bg-blue-50 text-blue-700' : 'text-slate-700 hover:bg-slate-100'
                    }`
                  }
                >
                  {item.label}
                </NavLink>
              ))}
            </div>
            <div className="mt-3 border-t border-slate-100 pt-3">
              {user ? (
                <div className="flex items-center justify-between">
                  <div>
                    <div className="text-sm font-medium text-slate-900">{user.displayName}</div>
                    <div className="text-xs text-slate-500">{ROLE_LABELS[user.role]}</div>
                  </div>
                  <button type="button" onClick={handleLogout} className="btn-secondary text-xs">
                    Выйти
                  </button>
                </div>
              ) : (
                <div className="flex gap-2">
                  <Link
                    to="/login"
                    onClick={() => setMobileOpen(false)}
                    className="btn-secondary flex-1"
                  >
                    Войти
                  </Link>
                  <Link
                    to="/register"
                    onClick={() => setMobileOpen(false)}
                    className="btn-primary flex-1"
                  >
                    Регистрация
                  </Link>
                </div>
              )}
            </div>
          </div>
        )}
      </header>

      <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6">{children}</main>

      <footer className="border-t border-slate-200 bg-white py-4 text-center text-xs text-slate-500">
        <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-2 px-4 sm:px-6">
          <span>Информационная система «Электронная приёмная абитуриентов» • СПО РФ</span>
          <a
            href="/swagger"
            target="_blank"
            rel="noreferrer"
            className="font-medium text-blue-600 hover:underline"
          >
            Swagger API (/swagger)
          </a>
        </div>
      </footer>

      {tokenModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 p-4">
          <div className="card w-full max-w-md space-y-4 p-6">
            <div className="flex items-center justify-between">
              <h2 className="text-base font-semibold text-slate-900">Активировать токен роли (24ч)</h2>
              <button
                type="button"
                onClick={() => {
                  setTokenModalOpen(false);
                  setTokenError(null);
                }}
                className="text-slate-400 hover:text-slate-600"
              >
                <X className="h-4 w-4" />
              </button>
            </div>
            <p className="text-xs text-slate-500">
              Введите токен, выданный администратором. После активации вашей учётной записи будет присвоена указанная в токене роль.
            </p>
            {tokenError && (
              <div className="rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-xs text-red-700">
                {tokenError}
              </div>
            )}
            <form onSubmit={handleApplyToken} className="space-y-3">
              <div>
                <label className="label-text">Токен роли</label>
                <input
                  required
                  className="input-field font-mono"
                  placeholder="RT-..."
                  value={roleTokenInput}
                  onChange={(e) => setRoleTokenInput(e.target.value)}
                />
              </div>
              <div className="flex justify-end gap-2">
                <button
                  type="button"
                  onClick={() => {
                    setTokenModalOpen(false);
                    setTokenError(null);
                  }}
                  className="btn-secondary text-xs"
                >
                  Отмена
                </button>
                <button type="submit" disabled={applyingToken} className="btn-primary text-xs">
                  {applyingToken ? 'Применение...' : 'Применить роль'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}

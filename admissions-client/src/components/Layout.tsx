import React, { useState } from 'react';
import { GraduationCap, LogOut, Menu, X } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { ROLE_LABELS } from '../lib/formatters';
import { Link, NavLink, useNavigate } from '../lib/router';

interface NavItem {
  to: string;
  label: string;
}

export function Layout({ children }: { children: React.ReactNode }) {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const [mobileOpen, setMobileOpen] = useState(false);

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
        { to: '/applicant/applications', label: 'Заявления и рейтинг' },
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
    </div>
  );
}

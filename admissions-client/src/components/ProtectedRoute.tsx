import React from 'react';
import { useAuth } from '../context/AuthContext';
import { Navigate } from '../lib/router';
import { UserRole } from '../types/api';

export function ProtectedRoute({
  allowedRoles,
  children,
}: {
  allowedRoles?: UserRole[];
  children: React.ReactNode;
}) {
  const { user, loading } = useAuth();

  if (loading) {
    return (
      <div className="flex min-h-[40vh] items-center justify-center text-sm text-slate-500">
        Проверка авторизации...
      </div>
    );
  }

  if (!user) {
    return <Navigate to="/login" replace />;
  }

  if (allowedRoles && !allowedRoles.includes(user.role)) {
    const fallback =
      user.role === 'Admin' ? '/admin' : user.role === 'Officer' ? '/officer' : '/applicant/dashboard';
    return <Navigate to={fallback} replace />;
  }

  return <>{children}</>;
}

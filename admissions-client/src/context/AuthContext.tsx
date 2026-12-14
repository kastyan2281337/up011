import React, { createContext, useContext, useEffect, useState } from 'react';
import { apiClient, getStoredToken, setStoredToken } from '../lib/apiClient';
import { AuthResponse, LoginChallenge, UserSummary } from '../types/api';

interface RegisterPayload {
  email: string;
  password: string;
  lastName: string;
  firstName: string;
  middleName?: string;
  phone?: string;
}

interface AuthContextValue {
  user: UserSummary | null;
  loading: boolean;
  login: (email: string, password: string) => Promise<UserSummary>;
  register: (payload: RegisterPayload) => Promise<LoginChallenge>;
  verifyTwoFactor: (challengeToken: string, code: string) => Promise<UserSummary>;
  resendTwoFactor: (challengeToken: string) => Promise<LoginChallenge>;
  applyRoleToken: (token: string) => Promise<UserSummary>;
  logout: () => Promise<void>;
  refreshMe: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<UserSummary | null>(null);
  const [loading, setLoading] = useState(true);

  const refreshMe = async () => {
    const token = getStoredToken();
    if (!token) {
      setUser(null);
      setLoading(false);
      return;
    }
    try {
      const me = await apiClient.get<UserSummary>('/auth/me');
      setUser(me);
    } catch {
      setStoredToken(null);
      setUser(null);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void refreshMe();
  }, []);

  const login = async (email: string, password: string) => {
    const res = await apiClient.post<AuthResponse>('/auth/login', { email, password });
    setStoredToken(res.token);
    setUser(res.user);
    return res.user;
  };

  const register = async (payload: RegisterPayload) => {
    return await apiClient.post<LoginChallenge>('/auth/register', payload);
  };

  const verifyTwoFactor = async (challengeToken: string, code: string) => {
    const res = await apiClient.post<AuthResponse>('/auth/verify-2fa', { challengeToken, code });
    setStoredToken(res.token);
    setUser(res.user);
    return res.user;
  };

  const resendTwoFactor = async (challengeToken: string) => {
    return await apiClient.post<LoginChallenge>('/auth/resend-2fa', { challengeToken });
  };

  const applyRoleToken = async (token: string) => {
    const res = await apiClient.post<AuthResponse>('/auth/apply-role-token', { token });
    setStoredToken(res.token);
    setUser(res.user);
    return res.user;
  };

  const logout = async () => {
    try {
      if (getStoredToken()) {
        await apiClient.post('/auth/logout');
      }
    } catch {
      // ignore network/session errors during logout
    } finally {
      setStoredToken(null);
      setUser(null);
    }
  };

  return (
    <AuthContext.Provider
      value={{
        user,
        loading,
        login,
        register,
        verifyTwoFactor,
        resendTwoFactor,
        applyRoleToken,
        logout,
        refreshMe,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}

import React, { createContext, useContext, useState } from 'react';
import { apiRequest, getStoredAuth, setStoredAuth } from '../lib/api';
import type { AuthTokenResponse } from '../types/api';

interface AuthContextValue {
  auth: AuthTokenResponse | null;
  login: (email: string, password: string) => Promise<void>;
  register: (workspaceName: string, fullName: string, email: string, password: string) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [auth, setAuth] = useState<AuthTokenResponse | null>(() => getStoredAuth());

  const login = async (email: string, password: string) => {
    const res = await apiRequest<AuthTokenResponse>('/api/v1/auth/login', {
      method: 'POST',
      skipAuth: true,
      body: JSON.stringify({ email, password }),
    });
    setStoredAuth(res);
    setAuth(res);
  };

  const register = async (workspaceName: string, fullName: string, email: string, password: string) => {
    const res = await apiRequest<AuthTokenResponse>('/api/v1/auth/register', {
      method: 'POST',
      skipAuth: true,
      body: JSON.stringify({ workspaceName, fullName, email, password }),
    });
    setStoredAuth(res);
    setAuth(res);
  };

  const logout = () => {
    setStoredAuth(null);
    setAuth(null);
  };

  return (
    <AuthContext.Provider value={{ auth, login, register, logout }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}

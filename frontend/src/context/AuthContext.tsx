import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { api, tokenStorage } from '../lib/api';
import type { LoginResponse, SystemRole, UserProfile } from '../types/api';

interface AuthContextValue {
  user: UserProfile | null;
  loading: boolean;
  requirePasswordChange: boolean;
  login: (identifier: string, password: string) => Promise<LoginResponse>;
  completePasswordChange: (res: LoginResponse) => void;
  logout: () => Promise<void>;
  refreshProfile: () => Promise<void>;
  hasRole: (...roles: SystemRole[]) => boolean;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<UserProfile | null>(null);
  const [loading, setLoading] = useState(() => Boolean(tokenStorage.getAccess()));
  const [requirePasswordChange, setRequirePasswordChange] = useState(false);

  const refreshProfile = useCallback(async () => {
    const token = tokenStorage.getAccess();
    if (!token) {
      setUser(null);
      setLoading(false);
      return;
    }
    try {
      const { data } = await api.get<UserProfile>('/auth/me');
      setUser(data);
      setRequirePasswordChange(data.mustChangePassword);
    } catch {
      tokenStorage.clear();
      setUser(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    const token = tokenStorage.getAccess();
    if (!token) return;
    let active = true;
    api
      .get<UserProfile>('/auth/me')
      .then(({ data }) => {
        if (!active) return;
        setUser(data);
        setRequirePasswordChange(data.mustChangePassword);
      })
      .catch(() => {
        if (!active) return;
        tokenStorage.clear();
        setUser(null);
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  const login = async (identifier: string, password: string) => {
    const { data } = await api.post<LoginResponse>('/auth/login', { identifier, password });
    tokenStorage.set(data.accessToken, data.refreshToken);
    setUser(data.user);
    setRequirePasswordChange(data.requirePasswordChange);
    return data;
  };

  const completePasswordChange = (res: LoginResponse) => {
    tokenStorage.set(res.accessToken, res.refreshToken);
    setUser(res.user);
    setRequirePasswordChange(false);
  };

  const logout = async () => {
    try {
      const refresh = tokenStorage.getRefresh();
      if (refresh) {
        await api.post('/auth/logout', { refreshToken: refresh });
      }
    } catch {
      // ignore network error on logout
    }
    tokenStorage.clear();
    setUser(null);
    setRequirePasswordChange(false);
  };

  const hasRole = (...roles: SystemRole[]) => {
    if (!user) return false;
    return roles.some((r) => user.activeRoles.includes(r));
  };

  return (
    <AuthContext.Provider
      value={{ user, loading, requirePasswordChange, login, completePasswordChange, logout, refreshProfile, hasRole }}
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

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { fetchProfile, logoutSession, refreshSession } from "../services/identityApi";
import type { UserProfile } from "../types/auth";

interface AuthContextValue {
  // accessToken trzymamy wyłącznie w pamięci (ochrona przed XSS), refresh leci przez cookie HttpOnly
  accessToken: string | null;
  user: UserProfile | null;
  isInitializing: boolean;
  setSession: (accessToken: string, user: UserProfile) => void;
  setUser: (user: UserProfile) => void;
  reloadProfile: () => Promise<void>;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [accessToken, setAccessToken] = useState<string | null>(null);
  const [user, setUser] = useState<UserProfile | null>(null);
  const [isInitializing, setIsInitializing] = useState(true);

  useEffect(() => {
    let active = true;
    refreshSession()
      .then((res) => {
        if (!active) {
          return;
        }
        if (res.accessToken && res.user) {
          setAccessToken(res.accessToken);
          setUser(res.user);
        }
      })
      .catch(() => {
        // brak ważnego refresh cookie u gościa jest normalny
      })
      .finally(() => {
        if (active) {
          setIsInitializing(false);
        }
      });

    return () => {
      active = false;
    };
  }, []);

  const setSession = useCallback((token: string, profile: UserProfile) => {
    setAccessToken(token);
    setUser(profile);
  }, []);

  const reloadProfile = useCallback(async () => {
    if (!accessToken) {
      return;
    }
    const fresh = await fetchProfile(accessToken);
    setUser(fresh);
  }, [accessToken]);

  const logout = useCallback(async () => {
    try {
      await logoutSession();
    } finally {
      setAccessToken(null);
      setUser(null);
    }
  }, []);

  const value = useMemo(
    () => ({ accessToken, user, isInitializing, setSession, setUser, reloadProfile, logout }),
    [accessToken, user, isInitializing, setSession, reloadProfile, logout]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error("useAuth musi być użyte wewnątrz AuthProvider");
  }
  return ctx;
}

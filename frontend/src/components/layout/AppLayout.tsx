import {
  Crosshair,
  FlaskConical,
  LayoutDashboard,
  Menu,
  Moon,
  ShieldCheck,
  Sun,
  Swords,
  User,
  Users,
  Wallet,
  X
} from "lucide-react";
import { useState, type ReactNode } from "react";
import { NavLink } from "react-router-dom";
import { useHttpError } from "../../context/HttpErrorContext";
import { useTheme } from "../../context/ThemeContext";
import { useAuth } from "../../context/AuthContext";
import { HttpErrorPage } from "../../pages/HttpErrorPage";
import { PlayerAvatar } from "../ui/PlayerAvatar";

interface NavItem {
  to: string;
  label: string;
  icon: typeof LayoutDashboard;
}

const NAV_ITEMS: NavItem[] = [
  { to: "/", label: "Overview", icon: LayoutDashboard },
  { to: "/matches", label: "Matches", icon: Swords },
  { to: "/research", label: "AI Lab", icon: FlaskConical },
  { to: "/lfg", label: "LFG", icon: Crosshair },
  { to: "/squads", label: "Squads", icon: Users },
  { to: "/wallet", label: "Wallet", icon: Wallet },
  { to: "/auth", label: "Account", icon: User },
  { to: "/admin", label: "Admin", icon: ShieldCheck }
];

export function AppLayout({ children }: { children: ReactNode }) {
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const { theme, toggleTheme } = useTheme();
  const { user } = useAuth();
  const { activeError, clearHttpError } = useHttpError();
  const visibleNavItems = NAV_ITEMS.filter(
    (item) => item.to !== "/admin" || user?.role === "Admin"
  );

  return (
    <div className="min-h-screen text-slate-900 dark:text-[#e6edf3]">
      <header className="sticky top-0 z-30 border-b border-slate-200 bg-white dark:border-[#1e2631] dark:bg-[#0e1218]">
        <div className="mx-auto flex h-14 max-w-[1440px] items-center justify-between px-4 sm:px-6 lg:px-8">
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={() => setMobileMenuOpen((open) => !open)}
              aria-label="Toggle navigation menu"
              className="rounded-md p-1.5 text-slate-600 hover:bg-slate-100 lg:hidden dark:text-slate-300 dark:hover:bg-white/5"
            >
              {mobileMenuOpen ? <X className="h-5 w-5" /> : <Menu className="h-5 w-5" />}
            </button>
            <NavLink
              to="/"
              onClick={clearHttpError}
              className="flex items-center gap-2.5 text-slate-900 dark:text-white"
            >
              <span className="flex h-7 w-7 items-center justify-center rounded bg-[#e0a243] text-[#0b0e13]">
                <Crosshair className="h-4 w-4 stroke-[2.5]" />
              </span>
              <span className="text-sm font-extrabold tracking-tight uppercase">
                Sniper<span className="text-[#e0a243]">KOZA</span>
              </span>
            </NavLink>
          </div>

          <nav className="hidden h-full items-center gap-1 lg:flex">
            {visibleNavItems.map((item) => {
              const Icon = item.icon;
              return (
                <NavLink
                  key={item.to}
                  to={item.to}
                  onClick={clearHttpError}
                  className={({ isActive }) =>
                    `relative inline-flex h-full items-center gap-1.5 px-3 text-xs font-semibold transition-colors ${
                      isActive
                        ? "text-slate-900 dark:text-white"
                        : "text-slate-500 hover:text-slate-900 dark:text-[#8b949e] dark:hover:text-[#e6edf3]"
                    }`
                  }
                >
                  {({ isActive }) => (
                    <>
                      <Icon className={`h-3.5 w-3.5 ${isActive ? "text-[#e0a243]" : ""}`} />
                      <span>{item.label}</span>
                      {isActive && (
                        <span className="absolute right-2 bottom-0 left-2 h-[2px] bg-[#e0a243]" />
                      )}
                    </>
                  )}
                </NavLink>
              );
            })}
          </nav>

          <div className="flex items-center gap-2">
            {user && (
              <NavLink
                to="/auth"
                onClick={clearHttpError}
                className="hidden items-center gap-2 rounded-md border border-slate-200 bg-slate-50 px-2 py-1 text-xs font-medium text-slate-700 transition hover:bg-slate-100 sm:inline-flex dark:border-[#2a3340] dark:bg-[#161b22] dark:text-[#e6edf3] dark:hover:bg-[#1f2630]"
              >
                <PlayerAvatar
                  steamId64={user.steamId64 ?? user.id}
                  personaName={user.personaName ?? (user.email.endsWith("@steam.local") ? "Steam Player" : user.email.split("@")[0])}
                  avatarUrl={user.steamAvatarUrl}
                  size="sm"
                />
                <span className="max-w-[120px] truncate">
                  {user.personaName ?? (user.email.endsWith("@steam.local") ? "Steam Player" : user.email.split("@")[0])}
                </span>
              </NavLink>
            )}
            <button
              type="button"
              onClick={toggleTheme}
              aria-label="Toggle color theme"
              className="inline-flex items-center gap-1.5 rounded-md border border-slate-200 bg-white px-2.5 py-1.5 text-xs font-medium text-slate-700 transition hover:bg-slate-50 dark:border-[#2a3340] dark:bg-[#161b22] dark:text-[#c9d1d9] dark:hover:bg-[#1f2630]"
            >
              {theme === "dark" ? <Sun className="h-3.5 w-3.5 text-[#e0a243]" /> : <Moon className="h-3.5 w-3.5" />}
              <span className="hidden sm:inline">{theme === "dark" ? "Light" : "Dark"}</span>
            </button>
          </div>
        </div>

        {mobileMenuOpen && (
          <nav className="border-t border-slate-200 bg-white px-4 py-2 lg:hidden dark:border-[#1e2631] dark:bg-[#0e1218]">
            <div className="grid gap-0.5">
              {visibleNavItems.map((item) => {
                const Icon = item.icon;
                return (
                  <NavLink
                    key={item.to}
                    to={item.to}
                    onClick={() => {
                      clearHttpError();
                      setMobileMenuOpen(false);
                    }}
                    className={({ isActive }) =>
                      `flex items-center gap-2 rounded-md px-3 py-2 text-sm font-medium ${
                        isActive
                          ? "bg-[#e0a243]/15 text-[#e0a243]"
                          : "text-slate-700 hover:bg-slate-100 dark:text-[#8b949e] dark:hover:bg-white/5"
                      }`
                    }
                  >
                    <Icon className="h-4 w-4" />
                    <span>{item.label}</span>
                  </NavLink>
                );
              })}
            </div>
          </nav>
        )}
      </header>

      <main className="mx-auto max-w-[1440px] px-4 py-6 sm:px-6 lg:px-8">
        {activeError ? <HttpErrorPage error={activeError} /> : children}
      </main>
    </div>
  );
}

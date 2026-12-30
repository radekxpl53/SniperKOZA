import { BrowserRouter, Route, Routes } from "react-router-dom";
import { AppLayout } from "./components/layout/AppLayout";
import { AuthProvider } from "./context/AuthContext";
import { HttpErrorProvider } from "./context/HttpErrorContext";
import { ThemeProvider } from "./context/ThemeContext";
import { AdminPage } from "./pages/AdminPage";
import { AuthPage } from "./pages/AuthPage";
import { HttpErrorPage } from "./pages/HttpErrorPage";
import { LfgPage } from "./pages/LfgPage";
import { MatchesPage } from "./pages/MatchesPage";
import { OverviewPage } from "./pages/OverviewPage";
import { ResearchLabPage } from "./pages/ResearchLabPage";
import { SquadsPage } from "./pages/SquadsPage";
import { WalletPage } from "./pages/WalletPage";

export function App() {
  return (
    <ThemeProvider>
      <HttpErrorProvider>
        <AuthProvider>
          <BrowserRouter>
            <AppLayout>
              <Routes>
                <Route path="/" element={<OverviewPage />} />
                <Route path="/lfg" element={<LfgPage />} />
                <Route path="/wallet" element={<WalletPage />} />
                <Route path="/squads" element={<SquadsPage />} />
                <Route path="/matches" element={<MatchesPage />} />
                <Route path="/research" element={<ResearchLabPage />} />
                <Route path="/auth" element={<AuthPage />} />
                <Route path="/admin" element={<AdminPage />} />
                <Route
                  path="*"
                  element={
                    <HttpErrorPage
                      error={{
                        status: 404,
                        title: "Page Not Found",
                        detail: "The requested frontend route does not exist."
                      }}
                    />
                  }
                />
              </Routes>
            </AppLayout>
          </BrowserRouter>
        </AuthProvider>
      </HttpErrorProvider>
    </ThemeProvider>
  );
}

export default App;

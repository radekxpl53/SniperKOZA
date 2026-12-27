import { BrowserRouter, Route, Routes } from "react-router-dom";
import { AppLayout } from "./components/layout/AppLayout";
import { AuthProvider } from "./context/AuthContext";
import { HttpErrorProvider } from "./context/HttpErrorContext";
import { ThemeProvider } from "./context/ThemeContext";
import { AdminPage } from "./pages/AdminPage";
import { AuthPage } from "./pages/AuthPage";
import { HttpErrorPage } from "./pages/HttpErrorPage";
import { LfgPage } from "./pages/LfgPage";
import { ModulePlaceholderPage } from "./pages/ModulePlaceholderPage";
import { OverviewPage } from "./pages/OverviewPage";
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
                <Route
                  path="/matches"
                  element={
                    <ModulePlaceholderPage
                      title="Premier Matches & Demo Upload"
                      description="Inspect tick-level match metrics, EMA-5 career trends, and upload local .dem replays."
                      endpointPrefix="/api/matches"
                    />
                  }
                />
                <Route
                  path="/research"
                  element={
                    <ModulePlaceholderPage
                      title="Fuzzy AI Research Lab"
                      description="Experiment with FCM vs K-Means clustering, PCA projections, and ANFIS vs MLP metrics."
                      endpointPrefix="/api/research"
                    />
                  }
                />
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

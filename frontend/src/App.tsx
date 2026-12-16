import { BrowserRouter, Route, Routes } from "react-router-dom";
import { AppLayout } from "./components/layout/AppLayout";
import { AuthProvider } from "./context/AuthContext";
import { HttpErrorProvider } from "./context/HttpErrorContext";
import { ThemeProvider } from "./context/ThemeContext";
import { AdminPage } from "./pages/AdminPage";
import { AuthPage } from "./pages/AuthPage";
import { HttpErrorPage } from "./pages/HttpErrorPage";
import { ModulePlaceholderPage } from "./pages/ModulePlaceholderPage";
import { OverviewPage } from "./pages/OverviewPage";
import { SquadsPage } from "./pages/SquadsPage";

export function App() {
  return (
    <ThemeProvider>
      <HttpErrorProvider>
        <AuthProvider>
          <BrowserRouter>
            <AppLayout>
              <Routes>
                <Route path="/" element={<OverviewPage />} />
                <Route
                  path="/lfg"
                  element={
                    <ModulePlaceholderPage
                      title="LFG Recruitment Board"
                      description="Browse squad listings, filter by rank or role, and match candidates to tactical gaps."
                      endpointPrefix="/api/lfg"
                    />
                  }
                />
                <Route
                  path="/wallet"
                  element={
                    <ModulePlaceholderPage
                      title="Prepaid PLN Wallet & Addons"
                      description="Manage PLN balance, atomic transactions, timed LFG promotions, and PDF reports."
                      endpointPrefix="/api/billing"
                    />
                  }
                />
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

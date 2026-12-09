import { RouterProvider } from 'react-router-dom';
import type { ReactNode } from 'react';
import { router } from './app/routes';
import { ErrorBoundary, ToastProvider } from './shared/components';
import { UserPreferencesProvider } from './shared/preferences/UserPreferencesProvider';
import { AuthProvider } from './features/auth/AuthProvider';
import { useAuth } from './features/auth/AuthContext';

function AccountProviders({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  return (
    <ToastProvider key={user?.id ?? 'anonymous'}>
      <UserPreferencesProvider userId={user?.id}>{children}</UserPreferencesProvider>
    </ToastProvider>
  );
}

function App() {
  return (
    <ErrorBoundary>
      <AuthProvider>
        <AccountProviders>
          <RouterProvider router={router} />
        </AccountProviders>
      </AuthProvider>
    </ErrorBoundary>
  );
}

export default App;

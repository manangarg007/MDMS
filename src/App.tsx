import { RouterProvider } from 'react-router-dom';
import type { ReactNode } from 'react';
import { router } from './app/routes';
import { ToastProvider } from './shared/components';
import { THEME_STORAGE_KEY, ThemeProvider } from './shared/theme';
import { AuthProvider, useAuth } from './features/auth/AuthProvider';

function UserThemeProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  const storageKey = `${THEME_STORAGE_KEY}_${user?.id ?? 'anonymous'}`;
  return (
    <ThemeProvider key={user?.id ?? 'anonymous'} storageKey={storageKey}>
      {children}
    </ThemeProvider>
  );
}

function App() {
  return (
    <AuthProvider>
      <UserThemeProvider>
        <ToastProvider>
          <RouterProvider router={router} />
        </ToastProvider>
      </UserThemeProvider>
    </AuthProvider>
  );
}

export default App;

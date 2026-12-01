import { RouterProvider } from 'react-router-dom';
import { router } from './app/routes';
import { ToastProvider } from './shared/components';
import { ThemeProvider } from './shared/theme';
import { AuthProvider } from './features/auth/AuthProvider';

function App() {
  return (
    <ThemeProvider>
      <ToastProvider>
        <AuthProvider>
          <RouterProvider router={router} />
        </AuthProvider>
      </ToastProvider>
    </ThemeProvider>
  );
}

export default App;

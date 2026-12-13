import { LazyMotion, MotionConfig } from 'motion/react';
import { Route, Routes } from 'react-router';
import { routes } from './config/routes';
import { I18nProvider } from './features/i18n/I18nProvider';
import { SiteLayout } from './layouts/SiteLayout';
import { LandingPage } from './pages/LandingPage';
import { LegalLayout } from './layouts/LegalLayout';
import { NotFoundPage } from './pages/NotFoundPage';

// El código de animación se carga aparte: no bloquea el primer render.
const loadMotion = () => import('./motionFeatures').then((module) => module.default);

export function App() {
  return (
    <I18nProvider>
      <LazyMotion features={loadMotion} strict>
        <MotionConfig reducedMotion="user">
          <Routes>
            <Route element={<SiteLayout />}>
              <Route path={routes.home} element={<LandingPage />} />
              <Route path={routes.privacy} element={<LegalLayout kind="privacy" />} />
              <Route path={routes.terms} element={<LegalLayout kind="terms" />} />
              <Route path="*" element={<NotFoundPage />} />
            </Route>
          </Routes>
        </MotionConfig>
      </LazyMotion>
    </I18nProvider>
  );
}

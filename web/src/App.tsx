import { LazyMotion, MotionConfig } from 'motion/react';
import { BrowserRouter, Route, Routes } from 'react-router';
import { routes } from './config/routes';
import { I18nProvider } from './features/i18n/I18nProvider';
import { SiteLayout } from './layouts/SiteLayout';
import { LandingPage } from './pages/LandingPage';
import { NotFoundPage } from './pages/NotFoundPage';

// El código de animación se carga aparte: no bloquea el primer render.
const loadMotion = () => import('./motionFeatures').then((module) => module.default);

export function App() {
  return (
    <I18nProvider>
      <LazyMotion features={loadMotion} strict>
        <MotionConfig reducedMotion="user">
          <BrowserRouter>
            <Routes>
              <Route element={<SiteLayout />}>
                <Route path={routes.home} element={<LandingPage />} />
                <Route path="*" element={<NotFoundPage />} />
              </Route>
            </Routes>
          </BrowserRouter>
        </MotionConfig>
      </LazyMotion>
    </I18nProvider>
  );
}

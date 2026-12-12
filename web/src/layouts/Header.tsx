import { Menu, X } from 'lucide-react';
import { AnimatePresence } from 'motion/react';
import * as m from 'motion/react-m';
import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { ButtonLink } from '../components/Button';
import { LanguageSwitch } from '../components/LanguageSwitch';
import { Logo } from '../components/Logo';
import { routes } from '../config/routes';
import { sections } from '../config/site';
import { useI18n } from '../features/i18n/context';

export function Header() {
  const { t } = useI18n();
  const [open, setOpen] = useState(false);

  const links = [
    { href: `/#${sections.features}`, label: t.nav.features },
    { href: `/#${sections.customization}`, label: t.nav.customization },
    { href: `/#${sections.community}`, label: t.nav.community },
  ];

  useEffect(() => {
    if (!open) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false);
    };
    // Al pasar a escritorio el menú móvil deja de existir: se cierra.
    const wide = window.matchMedia('(min-width: 48rem)');
    const onWide = () => {
      if (wide.matches) setOpen(false);
    };
    window.addEventListener('keydown', onKey);
    wide.addEventListener('change', onWide);
    return () => {
      window.removeEventListener('keydown', onKey);
      wide.removeEventListener('change', onWide);
    };
  }, [open]);

  return (
    <header className="sticky top-0 z-40 border-b border-line/70 bg-ink/90 backdrop-blur-md">
      <div className="mx-auto flex h-16 max-w-6xl items-center gap-4 px-5 sm:px-8">
        <Link to={routes.home} aria-label={t.nav.home} className="rounded-lg">
          <Logo />
        </Link>

        <nav aria-label={t.nav.label} className="ml-auto hidden md:block">
          <ul className="flex items-center gap-1">
            {links.map((link) => (
              <li key={link.href}>
                <a
                  href={link.href}
                  className="rounded-lg px-3 py-2 text-sm font-medium text-soft transition-colors hover:text-fg"
                >
                  {link.label}
                </a>
              </li>
            ))}
          </ul>
        </nav>

        <div className="ml-auto flex items-center gap-2.5 md:ml-2">
          <LanguageSwitch />
          <ButtonLink
            href={`/#${sections.download}`}
            className="hidden min-h-10 px-4 sm:inline-flex"
          >
            {t.nav.download}
          </ButtonLink>
          <button
            type="button"
            className="grid size-10 place-items-center rounded-lg text-fg hover:bg-surface md:hidden"
            aria-expanded={open}
            aria-controls="mobile-menu"
            aria-label={open ? t.nav.closeMenu : t.nav.openMenu}
            onClick={() => setOpen((value) => !value)}
          >
            {open ? <X size={22} aria-hidden="true" /> : <Menu size={22} aria-hidden="true" />}
          </button>
        </div>
      </div>

      <AnimatePresence initial={false}>
        {open && (
          <m.nav
            id="mobile-menu"
            aria-label={t.nav.label}
            className="overflow-hidden border-t border-line/70 md:hidden"
            initial={{ height: 0, opacity: 0 }}
            animate={{ height: 'auto', opacity: 1 }}
            exit={{ height: 0, opacity: 0 }}
            transition={{ duration: 0.25, ease: [0.22, 1, 0.36, 1] }}
          >
            <ul className="mx-auto max-w-6xl px-5 py-3 sm:px-8">
              {links.map((link) => (
                <li key={link.href}>
                  <a
                    href={link.href}
                    onClick={() => setOpen(false)}
                    className="block rounded-lg px-2 py-3 text-base font-medium text-fg"
                  >
                    {link.label}
                  </a>
                </li>
              ))}
              <li className="pt-2 pb-1 sm:hidden">
                <ButtonLink
                  href={`/#${sections.download}`}
                  onClick={() => setOpen(false)}
                  className="w-full"
                >
                  {t.hero.primaryCta}
                </ButtonLink>
              </li>
            </ul>
          </m.nav>
        )}
      </AnimatePresence>
    </header>
  );
}

import type { AnchorHTMLAttributes, ReactNode } from 'react';

type Variant = 'primary' | 'secondary';

const base =
  'inline-flex min-h-11 items-center justify-center gap-2 rounded-xl px-5 text-[0.95rem] font-semibold transition-colors duration-200';

const variants: Record<Variant, string> = {
  // El lila y la tinta oscura son los del botón «Buscar letra» de la app.
  primary: 'bg-lilac text-lilac-ink hover:bg-[#ddcdfc] active:bg-[#bfa6f5]',
  secondary: 'border border-line bg-surface text-fg hover:border-[#454558] hover:bg-raised',
};

interface ButtonLinkProps extends AnchorHTMLAttributes<HTMLAnchorElement> {
  variant?: Variant;
  children: ReactNode;
}

export function ButtonLink({ variant = 'primary', className = '', ...props }: ButtonLinkProps) {
  return <a className={`${base} ${variants[variant]} ${className}`} {...props} />;
}

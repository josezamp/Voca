/** Isotipo de Voca. Mismo trazo y colores que el logo de desktop/VocaMenu.xaml. */
export function LogoMark({ size = 28 }: { size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <rect width="24" height="24" rx="7" fill="#3E3655" />
      <path
        d="M3 10l4 8 5-12m1 7l3 5 5-10"
        fill="none"
        stroke="#CBB7FF"
        strokeWidth="2.3"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  );
}

export function Logo({ size = 28 }: { size?: number }) {
  return (
    <span className="inline-flex items-center gap-2.5">
      <LogoMark size={size} />
      <span className="text-lg font-semibold tracking-tight text-fg">Voca</span>
    </span>
  );
}

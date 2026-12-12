import type { ReactNode } from 'react';

export function SectionHeading({
  id,
  title,
  children,
  aside,
}: {
  id: string;
  title: string;
  children?: ReactNode;
  aside?: ReactNode;
}) {
  return (
    <div className="max-w-2xl">
      {aside}
      <h2
        id={id}
        className="font-display text-3xl leading-[1.1] font-bold tracking-tight text-balance sm:text-[2.6rem]"
      >
        {title}
      </h2>
      {children && (
        <p className="mt-4 text-lg leading-relaxed text-pretty text-muted">{children}</p>
      )}
    </div>
  );
}

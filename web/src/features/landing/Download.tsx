import { Info } from 'lucide-react';
import { Fragment, type ReactNode } from 'react';
import { ButtonLink } from '../../components/Button';
import { ExternalLink } from '../../components/ExternalLink';
import { Reveal } from '../../components/Reveal';
import { SectionHeading } from '../../components/SectionHeading';
import { distribution, hasInstaller } from '../../config/distribution';
import { sections } from '../../config/site';
import { useI18n } from '../i18n/context';

/** Reemplaza {clave} por un nodo. Deja el texto traducible y los comandos fuera del diccionario. */
function fill(template: string, values: Record<string, ReactNode>) {
  return template
    .split(/\{(\w+)\}/)
    .map((part, index) => <Fragment key={index}>{index % 2 ? values[part] : part}</Fragment>);
}

const code = 'rounded-md bg-raised px-1.5 py-0.5 font-mono text-[0.85em] text-soft';

export function Download() {
  const { t } = useI18n();
  const d = t.download;
  const { desktop, platform, scripts, extension, installer, installerRequirements } = distribution;
  const i = d.installer;
  // Con un instalador publicado: requisitos y pasos del instalador. Sin él, los del paquete ZIP.
  const requirements = hasInstaller
    ? [
        { name: `${installerRequirements.windows} ${platform.arch}`, note: i.noAdmin },
        { name: installerRequirements.runtime, note: i.runtimeIncluded },
        {
          name: `${distribution.browsers.join(d.requirements.browserJoin)} ${extension.minimumChromeVersion} ${d.requirements.minVersion}`,
          note: d.requirements.browsers,
        },
      ]
    : [
        { name: `${platform.os} ${platform.arch}`, note: '' },
        { name: distribution.runtime, note: d.requirements.runtime },
        {
          name: `${distribution.browsers.join(d.requirements.browserJoin)} ${extension.minimumChromeVersion} ${d.requirements.minVersion}`,
          note: d.requirements.browsers,
        },
        { name: distribution.buildTools.join(' + '), note: d.requirements.build },
      ];
  const steps = hasInstaller ? i.steps : d.steps;
  const megabytes = (installer.sizeBytes ?? 0) / (1024 * 1024);

  return (
    <section
      id={sections.download}
      aria-labelledby="download-title"
      className="mx-auto max-w-6xl px-5 py-20 sm:px-8 sm:py-28"
    >
      <Reveal>
        <SectionHeading id="download-title" title={d.title} />
      </Reveal>

      <Reveal className="mt-10 grid grid-cols-[minmax(0,1fr)] gap-4 lg:grid-cols-[minmax(0,6fr)_minmax(0,5fr)]">
        <div className="rounded-2xl bg-surface p-6 sm:p-8">
          {hasInstaller && installer.url ? (
            <>
              <ButtonLink href={installer.url}>{i.cta}</ButtonLink>
              {desktop.url && (
                <p className="mt-4 text-sm text-muted">
                  <ExternalLink href={desktop.url} className="text-soft">
                    {i.zip}
                  </ExternalLink>{' '}
                  · {i.zipNote}
                </p>
              )}
            </>
          ) : desktop.url ? (
            <ButtonLink href={desktop.url}>{d.downloadCta}</ButtonLink>
          ) : (
            <>
              <div className="flex gap-3">
                <Info size={22} className="mt-0.5 shrink-0 text-accent" aria-hidden="true" />
                <div>
                  <h3 className="text-xl font-semibold tracking-tight">{d.statusTitle}</h3>
                  <p className="mt-2 leading-relaxed text-pretty text-muted">{d.statusBody}</p>
                </div>
              </div>
              <ButtonLink
                href={distribution.sourceUrl}
                target="_blank"
                rel="noreferrer"
                variant="secondary"
                className="mt-6"
              >
                {d.sourceCta}
              </ButtonLink>
            </>
          )}

          <dl className="mt-8 grid grid-cols-2 gap-6 border-t border-line pt-6">
            <div>
              <dt className="text-sm text-muted">{d.version}</dt>
              <dd className="mt-1 font-display text-2xl font-semibold tabular-nums">
                {hasInstaller ? installer.version : distribution.version}
                <span className="ml-2 font-sans text-sm font-normal text-muted">
                  {d.versionNote}
                </span>
              </dd>
            </div>
            <div>
              <dt className="text-sm text-muted">{d.platform}</dt>
              <dd className="mt-1 font-display text-2xl font-semibold">
                {platform.os} {platform.arch}
              </dd>
            </div>
            {hasInstaller && (
              <>
                <div>
                  <dt className="text-sm text-muted">{i.size}</dt>
                  <dd className="mt-1 font-display text-2xl font-semibold tabular-nums">
                    {megabytes.toFixed(1)} MB
                  </dd>
                </div>
                <div className="col-span-2">
                  <dt className="text-sm text-muted">{i.sha256}</dt>
                  <dd className="mt-1 font-mono text-sm break-all text-soft">{installer.sha256}</dd>
                  <dd className="mt-1 text-sm text-muted">{i.sha256Note}</dd>
                </div>
              </>
            )}
          </dl>
        </div>

        <div className="rounded-2xl border border-line p-6 sm:p-8">
          <h3 className="text-lg font-semibold tracking-tight">{d.requirementsTitle}</h3>
          <ul className="mt-4 space-y-3">
            {requirements.map((item) => (
              <li key={item.name} className="leading-snug">
                <span className="font-medium">{item.name}</span>
                {item.note && <span className="text-muted"> · {item.note}</span>}
              </li>
            ))}
          </ul>

          <h3 className="mt-8 text-lg font-semibold tracking-tight">{d.extensionTitle}</h3>
          <p className="mt-2 leading-relaxed text-pretty text-muted">
            {hasInstaller ? i.compatibilityBody : d.extensionBody}
          </p>
          {hasInstaller && extension.chromeWebStore.url && (
            <ButtonLink
              href={extension.chromeWebStore.url}
              target="_blank"
              rel="noreferrer"
              variant="secondary"
              className="mt-4"
            >
              Chrome Web Store
            </ButtonLink>
          )}
        </div>
      </Reveal>

      <Reveal className="mt-14 max-w-3xl">
        <h3 className="text-xl font-semibold tracking-tight">{d.installTitle}</h3>
        <ol className="mt-6 space-y-5">
          {steps.map((step, index) => (
            <li key={index} className="flex gap-4">
              <span
                aria-hidden="true"
                className="grid size-7 shrink-0 place-items-center rounded-full bg-raised text-sm font-semibold text-lilac tabular-nums"
              >
                {index + 1}
              </span>
              <p className="leading-relaxed text-pretty text-soft">
                {fill(step, {
                  prepare: <code className={code}>{scripts.prepare}</code>,
                  register: <code className={code}>{scripts.register}</code>,
                  extension: <code className={code}>{scripts.extensionFolder}</code>,
                })}
              </p>
            </li>
          ))}
        </ol>
        <p className="mt-6 text-sm leading-relaxed text-muted">
          {hasInstaller ? `${i.instructions}:` : d.installNote}{' '}
          <ExternalLink href={`${distribution.sourceUrl}#readme`} className="text-soft">
            README
          </ExternalLink>
        </p>
      </Reveal>
    </section>
  );
}

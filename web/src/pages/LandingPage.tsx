import { useEffect } from 'react';
import { Community } from '../features/landing/Community';
import { Customization } from '../features/landing/Customization';
import { Download } from '../features/landing/Download';
import { Features } from '../features/landing/Features';
import { Hero } from '../features/landing/Hero';
import { HowItWorks } from '../features/landing/HowItWorks';

export function LandingPage() {
  // Si se entra con un ancla (por ejemplo /#descargas), la sección recién existe tras el primer render.
  useEffect(() => {
    const id = decodeURIComponent(window.location.hash.slice(1));
    if (id) document.getElementById(id)?.scrollIntoView();
  }, []);

  return (
    <>
      <Hero />
      <Features />
      <HowItWorks />
      <Customization />
      <Community />
      <Download />
    </>
  );
}

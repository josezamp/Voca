import { Community } from '../features/landing/Community';
import { Customization } from '../features/landing/Customization';
import { Download } from '../features/landing/Download';
import { Features } from '../features/landing/Features';
import { Hero } from '../features/landing/Hero';
import { HowItWorks } from '../features/landing/HowItWorks';

export function LandingPage() {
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

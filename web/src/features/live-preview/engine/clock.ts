/**
 * Reloj de reproducción simulado. Calcula la posición a partir de un reloj monotónico,
 * sin temporizadores propios: mientras nadie le pregunta la hora, no hace trabajo.
 */
export class SimClock {
  private base = 0;
  private startedAt: number | null = null;

  constructor(
    readonly duration: number,
    readonly loop = true,
    private readonly now: () => number = () => performance.now(),
  ) {}

  get running(): boolean {
    return this.startedAt !== null;
  }

  get time(): number {
    const elapsed = this.startedAt === null ? 0 : (this.now() - this.startedAt) / 1000;
    const total = this.base + elapsed;
    if (total < this.duration) return total;
    return this.loop ? total % this.duration : this.duration;
  }

  /** Solo sin repetición: la pista llegó al final. */
  get ended(): boolean {
    return !this.loop && this.time >= this.duration;
  }

  play(): void {
    if (this.startedAt !== null) return;
    if (this.ended) this.base = 0;
    this.startedAt = this.now();
  }

  pause(): void {
    if (this.startedAt === null) return;
    this.base = this.time;
    this.startedAt = null;
  }

  seek(seconds: number): void {
    this.base = Math.min(this.duration, Math.max(0, seconds));
    if (this.startedAt !== null) this.startedAt = this.now();
  }
}

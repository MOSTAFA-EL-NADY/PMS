import { Component, OnDestroy, ElementRef, ViewChild, AfterViewInit } from '@angular/core';

@Component({
  selector: 'app-particle-canvas',
  standalone: true,
  template: `
    <canvas #canvas id="particle-canvas"></canvas>
    <div class="glow-overlay"></div>
  `
})
export class ParticleCanvasComponent implements AfterViewInit, OnDestroy {
  @ViewChild('canvas') canvasRef!: ElementRef<HTMLCanvasElement>;

  private animationId = 0;
  private particles: any[] = [];
  private readonly calm = window.matchMedia('(prefers-reduced-motion: reduce)');
  /** Undoes the listeners. */
  private stop = () => {};
  private w = 0;
  private h = 0;

  ngAfterViewInit() {
    this.init();
  }

  private init() {
    const canvas = this.canvasRef.nativeElement;
    const ctx = canvas.getContext('2d')!;
    const colors = [
      'rgba(139,92,246,', 'rgba(124,58,237,',
      'rgba(59,130,246,', 'rgba(167,139,250,', 'rgba(255,255,255,'
    ];

    const resize = () => {
      this.w = canvas.width  = window.innerWidth;
      this.h = canvas.height = window.innerHeight;
    };

    const createParticle = () => {
      const color = colors[Math.floor(Math.random() * colors.length)];
      const r = Math.random() * 2 + 0.5;
      return {
        x: Math.random() * this.w, y: Math.random() * this.h,
        vx: (Math.random() - 0.5) * 0.35, vy: (Math.random() - 0.5) * 0.35,
        r, color: color + (Math.random() * 0.4 + 0.1) + ')', glow: r > 1.8
      };
    };

    resize();
    for (let i = 0; i < 100; i++) this.particles.push(createParticle());

    const draw = () => {
      cancelAnimationFrame(this.animationId);
      ctx.clearRect(0, 0, this.w, this.h);
      for (const p of this.particles) {
        p.x += p.vx; p.y += p.vy;
        if (p.x < 0) p.x = this.w; if (p.x > this.w) p.x = 0;
        if (p.y < 0) p.y = this.h; if (p.y > this.h) p.y = 0;
        if (p.glow) {
          const g = ctx.createRadialGradient(p.x, p.y, 0, p.x, p.y, p.r * 4);
          g.addColorStop(0, p.color); g.addColorStop(1, 'transparent');
          ctx.beginPath(); ctx.arc(p.x, p.y, p.r * 4, 0, Math.PI * 2);
          ctx.fillStyle = g; ctx.fill();
        }
        ctx.beginPath(); ctx.arc(p.x, p.y, p.r, 0, Math.PI * 2);
        ctx.fillStyle = p.color; ctx.fill();
      }
      // The device asks for less motion: one still picture.
      if (!this.calm.matches) this.animationId = requestAnimationFrame(draw);
    };
    const onResize = () => { resize(); if (this.calm.matches) draw(); };
    window.addEventListener('resize', onResize);
    this.calm.addEventListener('change', draw);
    this.stop = () => {
      window.removeEventListener('resize', onResize);
      this.calm.removeEventListener('change', draw);
    };
    draw();
  }

  ngOnDestroy() {
    this.stop();
    cancelAnimationFrame(this.animationId);
  }
}

import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SlicePipe } from '@angular/common';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, SlicePipe],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent {
  activePeriod = 'Today';
  periods = ['Today', 'This Week', 'This Month'];

  constructor(public data: StaticDataService) {}

  get barMax() { return Math.max(...this.data.salesChartData); }
  barHeight(v: number) { return Math.round((v / this.barMax) * 100) + '%'; }

  donutGradient() {
    const [c, ca, w] = this.data.paymentMix;
    const cashDeg   = (c.pct / 100) * 360;
    const cardDeg   = cashDeg + (ca.pct / 100) * 360;
    return `conic-gradient(var(--color-success) 0deg ${cashDeg}deg, var(--accent-blue) ${cashDeg}deg ${cardDeg}deg, var(--accent-orange) ${cardDeg}deg 360deg)`;
  }
}

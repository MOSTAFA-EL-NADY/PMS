import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SlicePipe } from '@angular/common';
import { TranslocoDirective } from '@jsverse/transloco';
import { StaticDataService } from '../../core/services/static-data.service';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, SlicePipe, TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent {
  /** Period codes → `common.periods.*`. */
  activePeriod = 'today';
  periods = ['today', 'thisWeek', 'thisMonth'];

  constructor(public data: StaticDataService) {}

  get kpi() { return this.data.kpiData; }

  get barMax() { return Math.max(...this.data.salesChartData); }
  barHeight(v: number) { return Math.round((v / this.barMax) * 100) + '%'; }

  donutGradient() {
    const [c, ca] = this.data.paymentMix;
    const cashDeg   = (c.pct / 100) * 360;
    const cardDeg   = cashDeg + (ca.pct / 100) * 360;
    return `conic-gradient(var(--color-success) 0deg ${cashDeg}deg, var(--accent-blue) ${cashDeg}deg ${cardDeg}deg, var(--accent-orange) ${cardDeg}deg 360deg)`;
  }
}

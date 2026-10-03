import { Component } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { StaticDataService } from '../../core/services/static-data.service';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';

@Component({
  selector: 'app-reports',
  standalone: true,
  imports: [TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './reports.component.html',
  styleUrl: './reports.component.scss'
})
export class ReportsComponent {
  /** Period codes → `common.periods.*`; report codes → `reports.tabs.*`. */
  activePeriod = 'thisMonth';
  periods = ['today', 'thisWeek', 'thisMonth', 'thisYear'];
  activeReport = 'sales';
  reports = ['sales', 'inventory', 'customers', 'profitability'];

  constructor(public data: StaticDataService) {}

  get kpi() { return this.data.reportKpis; }

  get barMax() { return Math.max(...this.data.salesChartData); }
  barHeight(v: number) { return Math.round((v / this.barMax) * 100) + '%'; }
}

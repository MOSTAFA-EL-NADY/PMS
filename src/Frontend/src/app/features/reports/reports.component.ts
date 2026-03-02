import { Component } from '@angular/core';
import { TitleCasePipe } from '@angular/common';
import { StaticDataService } from '../../core/services/static-data.service';

@Component({
  selector: 'app-reports',
  standalone: true,
  imports: [TitleCasePipe],
  templateUrl: './reports.component.html',
  styleUrl: './reports.component.scss'
})
export class ReportsComponent {
  activePeriod = 'This Month';
  periods = ['Today','This Week','This Month','This Year'];
  activeReport = 'sales';
  reports = ['sales','inventory','customers','profitability'];

  constructor(public data: StaticDataService) {}

  get barMax() { return Math.max(...this.data.salesChartData); }
  barHeight(v: number) { return Math.round((v / this.barMax) * 100) + '%'; }
}

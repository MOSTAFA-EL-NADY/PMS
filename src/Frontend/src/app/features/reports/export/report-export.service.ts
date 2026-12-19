import { Injectable, inject } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom, forkJoin, map } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { ReportsApi } from '../../../core/api/reports.api';
import { PRICE_SCALE } from '../../../core/config/app-constants';
import { LanguageService } from '../../../core/i18n/language.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { TimeZoneService } from '../../../core/time/time-zone.service';
import { todayIn } from '../../../core/time/zoned-date';
import { ProductSort, ReportRange } from '../../../core/models/report.models';
import { DayRange, lastDay } from '../report-period';
import { downloadExcel } from './excel-export';
import { PrintFormatter, printReport } from './pdf-export';
import {
  ExportContext, ExportPeriod, buildCashiersExport, buildProductsExport, buildProfitExport, buildSuppliersExport, buildSalesExport, buildStockExport,
} from './report-export.builder';
import { ExportDocument } from './report-export.model';

export type ExportFormat = 'excel' | 'pdf';

/** What the reports screen shows right now — the export reproduces exactly that, with every row. */
export interface ExportRequest {
  tab: 'sales' | 'products' | 'cashiers' | 'profit' | 'suppliers' | 'inventory';
  format: ExportFormat;
  /** Null on the stock tab (stock is "now"). */
  range: ReportRange | null;
  days: DayRange | null;
  /** The chosen store (id and name), or undefined / null for every store. */
  storeId?: string;
  storeName: string | null;
  sort: ProductSort;
  slowMoverDays: number;
}

/** Builds report exports in the browser, in the signed-in user's language. */
@Injectable({ providedIn: 'root' })
export class ReportExportService {
  private api = inject(ReportsApi);
  private transloco = inject(TranslocoService);
  private format = inject(LocaleFormatService);
  private language = inject(LanguageService);
  private auth = inject(AuthService);
  private zones = inject(TimeZoneService);

  async export(request: ExportRequest): Promise<void> {
    const doc = await this.build(request);
    if (request.format === 'excel') {
      await downloadExcel(doc);
    } else {
      printReport(doc, this.printFormatter(doc.timeZone));
    }
  }

  private async build(r: ExportRequest): Promise<ExportDocument> {
    const ctx = this.context(r.storeName, r.storeId);
    const storeId = r.storeId || undefined;

    if (r.tab === 'inventory') {
      const data = await firstValueFrom(forkJoin({
        totals: this.api.inventoryValuationTotals(storeId),
        valuation: this.api.allInventoryValuation(storeId),
        slowMovers: this.api.allSlowMovers(storeId, r.slowMoverDays),
      }));
      return buildStockExport(ctx, { ...data, slowMoverDays: r.slowMoverDays, today: todayIn(this.zones.forStore(r.storeId)) });
    }

    const period = this.period(r.days!);
    if (r.tab === 'suppliers') {
      const data = await firstValueFrom(forkJoin({
        totals: this.api.supplierTotals(r.range!),
        rows: this.api.allSuppliers(r.range!),
        aging: this.api.allSupplierAging(storeId),
        costChanges: this.api.allCostChanges(r.range!),
      }));
      return buildSuppliersExport(ctx, period, data);
    }
    if (r.tab === 'cashiers') {
      const data = await firstValueFrom(forkJoin({
        totals: this.api.cashierTotals(r.range!),
        rows: this.api.allCashiers(r.range!),
      }));
      return buildCashiersExport(ctx, period, data);
    }
    if (r.tab === 'profit') {
      return buildProfitExport(ctx, period, await firstValueFrom(this.api.profit(r.range!)));
    }
    if (r.tab === 'products') {
      const rows = await firstValueFrom(this.api.allProducts(r.range!, r.sort));
      return buildProductsExport(ctx, period, r.sort, rows);
    }
    const data = await firstValueFrom(forkJoin({
      summary: this.api.summary(r.range!),
      trend: this.api.salesTrend(r.range!).pipe(map(t => t.days)),
      categories: this.api.allCategories(r.range!),
      stores: this.api.allStores(r.range!),
    }));
    return buildSalesExport(ctx, period, data);
  }

  private context(storeName: string | null, storeId?: string): ExportContext {
    const lang = this.language.current();
    return {
      t: (key, params) => this.transloco.translate(key, params),
      lang,
      dir: this.language.isRtl(lang) ? 'rtl' : 'ltr',
      currency: this.format.currency,
      organization: this.auth.user()?.tenantName ?? '',
      store: storeName ?? this.transloco.translate('sales.history.allStores'),
      createdAt: this.format.date(new Date(), 'dateTime', this.zones.forStore(storeId)),
      timeZone: this.zones.forStore(storeId),
    };
  }

  /** "1 Nov 2026 – 21 Nov 2026" (one date for a single day) plus ISO dates for the file name. */
  private period(days: DayRange): ExportPeriod {
    const last = lastDay(days);
    const first = this.format.date(days.first);
    const end = this.format.date(last);
    return { label: first === end ? first : `${first} – ${end}`, firstDay: days.first, lastDay: last };
  }

  private printFormatter(timeZone?: string): PrintFormatter {
    return {
      money: v => this.format.money(v),
      unitMoney: v => this.format.unitMoney(v, PRICE_SCALE),
      count: v => this.format.number(v),
      percent: v => this.format.percent(v, false, 1),
      date: v => this.format.date(v),
      dateTime: v => this.format.date(v, 'dateTime', timeZone),
    };
  }
}

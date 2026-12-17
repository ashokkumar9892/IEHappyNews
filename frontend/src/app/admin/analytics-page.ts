import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AdminApi, problemMessage } from '../core/api.service';
import { AnalyticsSummary, DailyPoint, TopItem } from '../core/models';
import { BarChart, ToastService } from './admin-ui';

@Component({
  selector: 'wr-analytics-page',
  imports: [FormsModule, DecimalPipe, DatePipe, BarChart],
  template: `
    <div class="mb-4 flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 class="wr-page-title">Analytics</h1>
        <p class="wr-muted">Visitors are estimated with a daily-rotating anonymous code — no IP addresses are stored. Bots, rapid repeat clicks and editors' own visits are filtered out of “valid” counts.</p>
      </div>
    </div>

    <div class="wr-card mb-4 flex flex-wrap items-end gap-3 p-3">
      <div>
        <label class="wr-label" for="range">Date range</label>
        <select id="range" class="wr-input" [(ngModel)]="range" (ngModelChange)="range !== 'custom' && load()">
          @for (r of ranges; track r.value) { <option [value]="r.value">{{ r.label }}</option> }
        </select>
      </div>
      @if (range === 'custom') {
        <div><label class="wr-label" for="from">From</label><input id="from" class="wr-input" type="date" [(ngModel)]="from" /></div>
        <div><label class="wr-label" for="to">To</label><input id="to" class="wr-input" type="date" [(ngModel)]="to" /></div>
        <button class="wr-btn wr-btn-primary" type="button" (click)="load()" [disabled]="!from || !to">Apply</button>
      }
      <span class="flex-1"></span>
      <div class="flex flex-wrap gap-2">
        <a class="wr-btn wr-btn-sm" [href]="exportUrl('daily')" download>⬇ Daily CSV</a>
        <a class="wr-btn wr-btn-sm" [href]="exportUrl('stories')" download>⬇ Stories CSV</a>
        <a class="wr-btn wr-btn-sm" [href]="exportUrl('ads')" download>⬇ Advertisements CSV</a>
      </div>
    </div>

    @if (s(); as s) {
      <p class="mb-3 text-sm text-stone-600">{{ s.from | date: 'MMM d, y' }} – {{ s.to | date: 'MMM d, y' }}</p>
      <div class="grid grid-cols-2 gap-3 md:grid-cols-4">
        <div class="wr-stat"><div class="wr-stat-value">{{ s.estimatedVisitors | number }}</div><div class="wr-stat-label">Estimated visitors</div></div>
        <div class="wr-stat"><div class="wr-stat-value">{{ s.pageViews | number }}</div><div class="wr-stat-label">Page views</div></div>
        <div class="wr-stat">
          <div class="wr-stat-value">{{ s.storyClicksValid | number }}</div><div class="wr-stat-label">Story clicks (valid)</div>
          <div class="mt-1 text-xs text-stone-500">{{ s.storyClicksRaw | number }} raw</div>
        </div>
        <div class="wr-stat">
          <div class="wr-stat-value">{{ s.adClicksValid | number }}</div><div class="wr-stat-label">Ad clicks (valid)</div>
          <div class="mt-1 text-xs text-stone-500">{{ s.adClicksRaw | number }} raw · {{ s.adImpressions | number }} impressions · {{ s.adClickThroughRate }}% CTR</div>
        </div>
      </div>

      <div class="wr-card mt-4 grid gap-6 md:grid-cols-2">
        <wr-bar-chart title="Estimated visitors" [points]="series('visitors')" />
        <wr-bar-chart title="Page views" [points]="series('pageViews')" />
        <wr-bar-chart title="Story clicks" [points]="series('storyClicks')" />
        <wr-bar-chart title="Advertisement clicks" [points]="series('adClicks')" />
      </div>

      <div class="mt-4 grid gap-4 lg:grid-cols-2">
        @for (t of tables(); track t.title) {
          <div class="wr-card overflow-x-auto">
            <h2 class="wr-card-title">{{ t.title }}</h2>
            <table class="wr-table">
              <thead><tr><th>{{ t.col }}</th><th class="text-right">Valid clicks</th><th class="text-right">Raw</th>@if (t.ads) { <th class="text-right">Impr.</th><th class="text-right">CTR</th> }</tr></thead>
              <tbody>
                @for (r of t.rows; track r.id + r.title) {
                  <tr>
                    <td class="max-w-xs"><div class="font-semibold">{{ r.title }}</div>@if (r.subtitle) { <div class="text-xs text-stone-500">{{ r.subtitle }}</div> }</td>
                    <td class="text-right tabular-nums">{{ r.validClicks | number }}</td>
                    <td class="text-right tabular-nums text-stone-500">{{ r.clicks | number }}</td>
                    @if (t.ads) { <td class="text-right tabular-nums">{{ r.impressions | number }}</td><td class="text-right tabular-nums">{{ r.clickThroughRate }}%</td> }
                  </tr>
                } @empty { <tr><td [attr.colspan]="t.ads ? 5 : 3" class="py-4 text-center text-stone-500">No data for this period.</td></tr> }
              </tbody>
            </table>
          </div>
        }
      </div>
    } @else {
      <p class="wr-muted">Loading…</p>
    }
  `
})
export class AnalyticsPage {
  private api = inject(AdminApi);
  private toast = inject(ToastService);
  readonly ranges = [
    { value: 'today', label: 'Today' }, { value: 'yesterday', label: 'Yesterday' }, { value: 'last7', label: 'Last 7 days' },
    { value: 'last30', label: 'Last 30 days' }, { value: 'thismonth', label: 'This month' }, { value: 'lastmonth', label: 'Last month' },
    { value: 'custom', label: 'Custom dates…' }
  ];
  range = 'last30';
  from = '';
  to = '';
  readonly s = signal<AnalyticsSummary | null>(null);

  readonly tables = computed(() => {
    const s = this.s();
    if (!s) return [];
    const rows = (title: string, col: string, items: TopItem[], ads = false) => ({ title, col, rows: items, ads });
    return [
      rows('Top stories', 'Story', s.topStories),
      rows('Top advertisements', 'Advertisement', s.topAds, true),
      rows('Top advertisers', 'Advertiser', s.topAdvertisers, true),
      rows('Most visited pages', 'Page', s.topPages.map(p => ({ ...p, validClicks: p.clicks })))
    ];
  });

  constructor() { this.load(); }

  async load() {
    try { this.s.set(await this.api.analytics(this.range, this.range === 'custom' ? this.from : null, this.range === 'custom' ? this.to : null)); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  series(key: keyof Omit<DailyPoint, 'date'>) {
    return (this.s()?.daily ?? []).map(p => ({ label: p.date, value: p[key] }));
  }

  exportUrl(type: string) {
    return this.api.exportUrl(type, this.range, this.range === 'custom' ? this.from : null, this.range === 'custom' ? this.to : null);
  }
}

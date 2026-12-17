import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AdminApi } from '../core/api.service';
import { AuditEntry, Dashboard } from '../core/models';
import { AuthService } from '../core/auth.service';
import { BarChart } from './admin-ui';

@Component({
  selector: 'wr-dashboard-page',
  imports: [RouterLink, DecimalPipe, DatePipe, BarChart],
  template: `
    <div class="mb-6 flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 class="wr-page-title">Good {{ greeting }}, {{ auth.user()?.displayName }}</h1>
        <p class="wr-muted">Here is today's news desk at a glance.</p>
      </div>
      <a class="wr-btn" href="/" target="_blank" rel="noopener">↗ Preview Website</a>
    </div>

    <div class="mb-6 flex flex-wrap gap-2">
      <a class="wr-btn wr-btn-primary" routerLink="/wire-room/stories/new">+ Add News Story</a>
      <a class="wr-btn" routerLink="/wire-room/advertisements/new">+ Add Advertisement</a>
      <a class="wr-btn" routerLink="/wire-room/submissions">Review Submissions @if (d()?.pendingSubmissions) { ({{ d()?.pendingSubmissions }}) }</a>
      <a class="wr-btn" routerLink="/wire-room/layout">Manage Homepage</a>
      <a class="wr-btn" routerLink="/wire-room/analytics">View Analytics</a>
      @if (auth.isAdmin()) { <a class="wr-btn" routerLink="/wire-room/settings">Website Settings</a> }
    </div>

    @if (d(); as d) {
      @if (d.layoutHasUnpublishedChanges) {
        <div class="wr-alert wr-alert-warn mb-4">The homepage layout has unpublished changes. <a class="wr-btn-link" routerLink="/wire-room/layout">Review and publish</a>.</div>
      }
      @if (d.hasDemoContent) {
        <div class="wr-alert wr-alert-info mb-4">The website is showing <strong>demonstration stories</strong>. Remove them in Website Settings before launch.</div>
      }
      <div class="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-6">
        @for (s of stats(); track s.label) {
          <a class="wr-stat block hover:border-stone-500" [routerLink]="s.link">
            <div class="wr-stat-value">{{ s.value | number }}</div>
            <div class="wr-stat-label">{{ s.label }}</div>
          </a>
        }
      </div>

      <div class="mt-6 grid gap-4 xl:grid-cols-3">
        <div class="wr-card xl:col-span-2">
          <div class="grid gap-6 md:grid-cols-2">
            <wr-bar-chart title="Estimated visitors per day" [points]="visitors()" />
            <wr-bar-chart title="Story clicks per day" [points]="storyClicks()" />
          </div>
        </div>
        <div class="wr-card">
          <h2 class="wr-card-title">Clicks</h2>
          <dl class="space-y-2 text-sm">
            <div class="flex justify-between"><dt>Today — stories</dt><dd class="font-bold tabular-nums">{{ d.todayStoryClicks | number }}</dd></div>
            <div class="flex justify-between"><dt>Today — advertisements</dt><dd class="font-bold tabular-nums">{{ d.todayAdClicks | number }}</dd></div>
            <div class="flex justify-between"><dt>Today — page views</dt><dd class="font-bold tabular-nums">{{ d.todayPageViews | number }}</dd></div>
            <div class="flex justify-between border-t pt-2"><dt>Last 7 days (all clicks)</dt><dd class="font-bold tabular-nums">{{ d.last7DaysClicks | number }}</dd></div>
            <div class="flex justify-between"><dt>Last 30 days (all clicks)</dt><dd class="font-bold tabular-nums">{{ d.last30DaysClicks | number }}</dd></div>
          </dl>
          <p class="wr-help mt-3">Counts exclude bots, rapid repeat clicks and editors' own visits.</p>
        </div>
      </div>

      <div class="mt-4 grid gap-4 lg:grid-cols-3">
        <div class="wr-card">
          <h2 class="wr-card-title">Most popular stories (30 days)</h2>
          <ol class="space-y-2 text-sm">
            @for (s of d.popularStories; track s.id) {
              <li class="flex justify-between gap-2"><a class="hover:underline" [routerLink]="['/wire-room/stories', s.id]">{{ s.title }}</a><span class="font-bold tabular-nums">{{ s.validClicks }}</span></li>
            } @empty { <li class="wr-muted">No clicks recorded yet.</li> }
          </ol>
        </div>
        <div class="wr-card">
          <h2 class="wr-card-title">Most popular advertisements (30 days)</h2>
          <ol class="space-y-2 text-sm">
            @for (a of d.popularAds; track a.id) {
              <li class="flex justify-between gap-2"><span>{{ a.title }}</span><span class="tabular-nums"><strong>{{ a.validClicks }}</strong> clicks · {{ a.clickThroughRate }}%</span></li>
            } @empty { <li class="wr-muted">No advertisement activity yet.</li> }
          </ol>
        </div>
        <div class="wr-card">
          <h2 class="wr-card-title">Recent activity</h2>
          <ul class="space-y-1.5 text-xs">
            @for (a of audit(); track a.auditLogId) {
              <li><span class="text-stone-500">{{ a.createdDate | date: 'MMM d, h:mm a' }}</span> · <strong>{{ a.userName || 'system' }}</strong> {{ a.action }} {{ a.entityType }}@if (a.details) { — {{ a.details }} }</li>
            } @empty { <li class="wr-muted">Nothing yet.</li> }
          </ul>
        </div>
      </div>
    } @else {
      <p class="wr-muted">Loading the news desk…</p>
    }
  `
})
export class DashboardPage {
  readonly auth = inject(AuthService);
  private api = inject(AdminApi);
  readonly d = signal<Dashboard | null>(null);
  readonly audit = signal<AuditEntry[]>([]);
  readonly greeting = new Date().getHours() < 12 ? 'morning' : new Date().getHours() < 17 ? 'afternoon' : 'evening';

  readonly stats = computed(() => {
    const d = this.d();
    if (!d) return [];
    return [
      { label: 'Published stories', value: d.totalPublishedStories, link: '/wire-room/stories' },
      { label: 'Published today', value: d.todayPublishedStories, link: '/wire-room/stories' },
      { label: 'Pending submissions', value: d.pendingSubmissions, link: '/wire-room/submissions' },
      { label: 'Archived stories', value: d.archivedStories, link: '/wire-room/stories' },
      { label: 'Active advertisements', value: d.activeAdvertisements, link: '/wire-room/advertisements' },
      { label: "Today's visitors", value: d.todayVisitors, link: '/wire-room/analytics' }
    ];
  });
  readonly visitors = computed(() => (this.d()?.last14Days ?? []).map(p => ({ label: p.date, value: p.visitors })));
  readonly storyClicks = computed(() => (this.d()?.last14Days ?? []).map(p => ({ label: p.date, value: p.storyClicks })));

  constructor() {
    this.api.dashboard().then(d => this.d.set(d));
    this.api.audit(12).then(a => this.audit.set(a)).catch(() => { });
  }
}

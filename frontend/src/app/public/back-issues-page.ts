import { Component, PendingTasks, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PublicApi } from '../core/api.service';
import { BackIssues } from '../core/models';
import { SeoService, SiteService } from '../core/site.service';
import { StoryView } from './story-view';

const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];

/** Back Issues — the archive, browsable by date, month, year, county and category, with headline search. */
@Component({
  selector: 'np-back-issues-page',
  imports: [FormsModule, StoryView],
  template: `
    <h2 class="np-page-title">Back Issues</h2>
    <p class="np-page-subtitle">Every happy headline we have ever printed, filed by date</p>
    <hr class="np-rule-double" />

    <form class="np-filters" (ngSubmit)="apply()" role="search" aria-label="Search back issues">
      <div class="np-search">
        <label class="np-label" for="bi-q">Search headlines</label>
        <input id="bi-q" class="np-input" name="q" [(ngModel)]="f.q" placeholder="e.g. library, puppy, Redlands" />
      </div>
      <div>
        <label class="np-label" for="bi-year">Year</label>
        <select id="bi-year" class="np-select" name="year" [(ngModel)]="f.year">
          <option [ngValue]="null">All years</option>
          @for (y of data()?.years ?? []; track y) { <option [ngValue]="y">{{ y }}</option> }
        </select>
      </div>
      <div>
        <label class="np-label" for="bi-month">Month</label>
        <select id="bi-month" class="np-select" name="month" [(ngModel)]="f.month" [disabled]="!f.year">
          <option [ngValue]="null">All months</option>
          @for (m of months; track $index) { <option [ngValue]="$index + 1">{{ m }}</option> }
        </select>
      </div>
      <div>
        <label class="np-label" for="bi-county">County</label>
        <select id="bi-county" class="np-select" name="county" [(ngModel)]="f.county">
          <option [ngValue]="null">All counties</option>
          @for (c of sites.site()?.counties ?? []; track c.slug) { <option [ngValue]="c.slug">{{ c.name }}</option> }
        </select>
      </div>
      <div>
        <label class="np-label" for="bi-cat">Category</label>
        <select id="bi-cat" class="np-select" name="category" [(ngModel)]="f.category">
          <option [ngValue]="null">All categories</option>
          @for (c of sites.site()?.categories ?? []; track c.slug) { <option [ngValue]="c.slug">{{ c.name }}</option> }
        </select>
      </div>
      <div><button class="np-button" type="submit">Search</button></div>
    </form>

    @if (data(); as d) {
      <p class="np-hint mt-2" aria-live="polite">{{ d.totalStories }} {{ d.totalStories === 1 ? 'story' : 'stories' }} found</p>
      @for (g of d.groups; track g.date) {
        <h3 class="np-issue-date"><time [attr.datetime]="g.date">{{ g.label }}</time></h3>
        <div class="np-columns">
          @for (s of g.stories; track s.id) { <np-story [story]="s" [size]="'Medium'" /> }
        </div>
      } @empty {
        <p class="np-notice">No back issues match your search. Try fewer words or a different month.</p>
      }
      @if (d.totalStories > d.pageSize) {
        <div class="np-pager">
          <button type="button" [disabled]="d.page <= 1" (click)="page(d.page - 1)">‹ Newer</button>
          <span>Page {{ d.page }} of {{ totalPages(d) }}</span>
          <button type="button" [disabled]="d.page >= totalPages(d)" (click)="page(d.page + 1)">Older ›</button>
        </div>
      }
    } @else {
      <p class="np-loading">Opening the archive drawers…</p>
    }
  `
})
export class BackIssuesPage {
  readonly sites = inject(SiteService);
  private api = inject(PublicApi);
  private seo = inject(SeoService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private tasks = inject(PendingTasks);
  readonly months = MONTHS;
  readonly data = signal<BackIssues | null>(null);
  f: { q: string; year: number | null; month: number | null; county: string | null; category: string | null } =
    { q: '', year: null, month: null, county: null, category: null };

  constructor() {
    this.route.queryParamMap.subscribe(p => {
      this.f = {
        q: p.get('q') ?? '',
        year: p.get('year') ? Number(p.get('year')) : null,
        month: p.get('month') ? Number(p.get('month')) : null,
        county: p.get('county'),
        category: p.get('category')
      };
      const pageNo = Number(p.get('page') ?? 1) || 1;
      this.tasks.run(() => this.load(pageNo));
    });
  }

  private async load(pageNo: number) {
    await this.sites.load();
    this.data.set(await this.api.backIssues({ ...this.f, month: this.f.year ? this.f.month : null, page: pageNo }));
    this.seo.set({
      title: 'Back Issues',
      description: `Browse the archive of good news from ${this.sites.site()?.geographicArea ?? 'our community'} by date, county and category.`,
      path: '/back-issues'
    });
  }

  apply() { this.navigate(1); }
  page(n: number) { this.navigate(n); }

  private navigate(pageNo: number) {
    this.router.navigate([], {
      queryParams: {
        q: this.f.q || null, year: this.f.year, month: this.f.year ? this.f.month : null,
        county: this.f.county, category: this.f.category, page: pageNo > 1 ? pageNo : null
      }
    });
  }

  totalPages(d: BackIssues) { return Math.max(1, Math.ceil(d.totalStories / d.pageSize)); }
}

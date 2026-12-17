import { Component, PendingTasks, RESPONSE_INIT, inject, input, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { PublicApi } from '../core/api.service';
import { StoryFeed } from '../core/models';
import { SeoService, SiteService } from '../core/site.service';
import { AdView } from './ad-view';
import { StoryView } from './story-view';

/** County and category pages: newest stories flowing down three newspaper columns, with ads interspersed. */
@Component({
  selector: 'np-section-page',
  imports: [StoryView, AdView],
  template: `
    @if (feed(); as f) {
      <h2 class="np-page-title">{{ f.title }}</h2>
      <p class="np-page-subtitle">{{ f.subtitle || 'The latest good news, newest first' }}</p>
      <hr class="np-rule-double" />
      @if (f.items.length) {
        <div class="np-columns mt-3">
          @for (item of f.items; track $index; let i = $index) {
            @if (item.story) {
              <np-story [story]="item.story" [size]="i === 0 && f.page === 1 ? 'Large' : (item.story.size === 'ExtraLarge' || item.story.size === 'Large' ? 'Medium' : item.story.size)" />
            } @else if (item.ad) {
              <np-ad [ad]="item.ad" />
            }
          }
        </div>
        <div class="np-pager">
          <button type="button" [disabled]="f.page <= 1" (click)="go(f.page - 1)">‹ Newer stories</button>
          <span>Page {{ f.page }} of {{ pages(f) }}</span>
          <button type="button" [disabled]="f.page >= pages(f)" (click)="go(f.page + 1)">Older stories ›</button>
        </div>
      } @else {
        <p class="np-notice">No stories in this section yet — good news is on its way!</p>
      }
    } @else if (missing()) {
      <h2 class="np-page-title">Section Not Found</h2>
      <p class="np-page-subtitle">That section of the paper doesn't exist.</p>
    } @else {
      <p class="np-loading">Fetching the latest edition…</p>
    }
  `
})
export class SectionPage {
  readonly slug = input<string | null>(null);
  private api = inject(PublicApi);
  private seo = inject(SeoService);
  private sites = inject(SiteService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private tasks = inject(PendingTasks);
  private responseInit = inject(RESPONSE_INIT, { optional: true });
  readonly feed = signal<StoryFeed | null>(null);
  readonly missing = signal(false);

  constructor() {
    this.route.paramMap.subscribe(() => this.tasks.run(() => this.load()));
    this.route.queryParamMap.subscribe(() => this.tasks.run(() => this.load()));
  }

  private lastKey = '';

  private async load() {
    const kind = (this.route.snapshot.data['kind'] ?? 'latest') as 'county' | 'category' | 'latest';
    const slug = this.route.snapshot.paramMap.get('slug');
    const page = Number(this.route.snapshot.queryParamMap.get('page') ?? 1) || 1;
    const key = `${kind}|${slug}|${page}`;
    if (key === this.lastKey) return;
    this.lastKey = key;
    try {
      await this.sites.load();
      const f = await this.api.feed(kind, slug, page);
      this.feed.set(f);
      this.missing.set(false);
      const area = this.sites.site()?.geographicArea ?? '';
      this.seo.set({
        title: page > 1 ? `${f.title} — Page ${page}` : f.title,
        description: kind === 'county' ? `Good news from ${f.title}: heartwarming, uplifting and humorous local stories.` : `${f.title} — positive local news from ${area}.`,
        path: kind === 'latest' ? '/latest' : `/${kind === 'county' ? 'section' : 'category'}/${slug}${page > 1 ? '?page=' + page : ''}`
      });
    } catch (e) {
      if (e instanceof HttpErrorResponse && e.status === 404) {
        this.missing.set(true);
        this.feed.set(null);
        if (this.responseInit) this.responseInit.status = 404;
        this.seo.set({ title: 'Section Not Found', path: '/', noindex: true });
      }
    }
  }

  pages(f: StoryFeed) { return Math.max(1, Math.ceil(f.totalStories / f.pageSize)); }

  go(page: number) {
    this.router.navigate([], { queryParams: { page: page > 1 ? page : null }, queryParamsHandling: 'merge' });
  }
}

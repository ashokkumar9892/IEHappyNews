import { Component, PendingTasks, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { PublicApi } from '../core/api.service';
import { Homepage, HomepageSection } from '../core/models';
import { SeoService, SiteService } from '../core/site.service';
import { AdView } from './ad-view';
import { StoryView } from './story-view';

/** Today's Edition — the newspaper front page, arranged in the Wire Room layout designer. */
@Component({
  selector: 'np-home-page',
  imports: [StoryView, AdView, RouterLink],
  template: `
    @if (page(); as p) {
      @if (p.isPreview) {
        <p class="np-demo-flag" style="border-style: solid">Draft preview — this layout is not yet published</p>
      }
      <div class="np-front">
        @for (section of p.sections; track $index; let first = $first) {
          <section class="np-section" [class]="'np-section np-section--' + section.type" [style.grid-template-columns]="columns(section)"
                   [attr.aria-label]="first ? 'Lead story' : null">
            @for (slot of section.slots; track $index) {
              <div class="np-slot">
                @for (item of slot.items; track $index; let i = $index) {
                  @if (item.story) {
                    <np-story [story]="item.story" [size]="item.size" [span]="slot.span"
                              [lead]="first && i === 0 && slot.span === 3" [eager]="first && i === 0" />
                  } @else if (item.ad) {
                    <np-ad [ad]="item.ad" [span]="slot.span" />
                  }
                }
              </div>
            }
          </section>
        }
      </div>

      @if (p.briefs.length) {
        <h2 class="np-heading">More Good News in Brief</h2>
        <div class="np-columns">
          @for (s of p.briefs; track s.id) { <np-story [story]="s" [compact]="true" /> }
        </div>
      }

      @if (!p.sections.length && !p.briefs.length) {
        <div class="np-notice" style="text-align:center">
          The first edition is on its way! Check back soon — or <a routerLink="/submit-story">share a happy story</a> with our editor.
        </div>
      }

      <p class="np-ornament" aria-hidden="true">❧ ❧ ❧</p>
      <p style="text-align:center" class="np-caps">
        <a routerLink="/back-issues">Browse Back Issues</a> &nbsp;·&nbsp; <a routerLink="/submit-story">Submit a Happy News Story</a>
      </p>
    } @else if (error()) {
      <p class="np-loading">We couldn't fetch today's edition. Please refresh the page in a moment.</p>
    } @else {
      <p class="np-loading">Setting today's type…</p>
    }
  `
})
export class HomePage {
  private api = inject(PublicApi);
  private sites = inject(SiteService);
  private seo = inject(SeoService);
  private route = inject(ActivatedRoute);
  readonly page = signal<Homepage | null>(null);
  readonly error = signal(false);

  constructor() {
    inject(PendingTasks).run(() => this.load());
  }

  private async load() {
    const preview = this.route.snapshot.queryParamMap.get('preview') === 'draft';
    try {
      const [site, home] = await Promise.all([this.sites.load(), this.api.homepage(preview)]);
      this.page.set(home);
      const lead = home.sections[0]?.slots[0]?.items[0]?.story;
      this.seo.set({
        path: '/',
        noindex: preview,
        image: lead?.imageUrl ?? null,
        jsonLd: {
          '@type': 'ItemList',
          name: `${site?.websiteName ?? ''} — Today's Edition`,
          itemListElement: home.sections.flatMap(s => s.slots.flatMap(sl => sl.items))
            .filter(i => i.story).slice(0, 20)
            .map((i, idx) => ({ '@type': 'ListItem', position: idx + 1, name: i.story!.headline, url: (site?.canonicalBaseUrl ?? '') + i.story!.link }))
        }
      });
    } catch {
      this.error.set(true);
    }
  }

  columns(section: HomepageSection): string {
    return section.slots.map(s => `minmax(0, ${s.span}fr)`).join(' ');
  }
}

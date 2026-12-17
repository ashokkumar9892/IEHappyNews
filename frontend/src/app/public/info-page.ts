import { Component, PendingTasks, RESPONSE_INIT, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { PublicApi } from '../core/api.service';
import { PublicPage } from '../core/models';
import { SeoService, SiteService } from '../core/site.service';

/** About Us, Contact, Privacy, Terms and Advertise pages — text is managed in Website Settings. */
@Component({
  selector: 'np-info-page',
  imports: [RouterLink],
  template: `
    @if (page(); as p) {
      <h2 class="np-page-title">{{ p.title }}</h2>
      <p class="np-page-subtitle">{{ sites.site()?.websiteName }}</p>
      <hr class="np-rule-double" />
      <article class="np-article mt-6">
        @for (para of p.paragraphs; track $index) { <p>{{ para }}</p> }
        @if (p.slug === 'contact' || p.slug === 'advertise') {
          <p style="text-align:center"><a class="np-button" [href]="'mailto:' + sites.site()?.contactEmail">Write to the Editor</a></p>
        }
        <p class="np-ornament" aria-hidden="true">❧</p>
        <p style="text-align:center"><a routerLink="/" class="np-caps">← Back to Today's Edition</a></p>
      </article>
    } @else {
      <p class="np-loading">Turning to the right page…</p>
    }
  `
})
export class InfoPage {
  readonly sites = inject(SiteService);
  private api = inject(PublicApi);
  private seo = inject(SeoService);
  readonly page = signal<PublicPage | null>(null);

  constructor() {
    const slug = inject(ActivatedRoute).snapshot.data['slug'] as string;
    inject(PendingTasks).run(async () => {
      await this.sites.load();
      const p = await this.api.page(slug);
      this.page.set(p);
      this.seo.set({ title: p.title, description: p.paragraphs[0]?.slice(0, 160), path: '/' + slug });
    });
  }
}

@Component({
  selector: 'np-not-found-page',
  imports: [RouterLink],
  template: `
    <h2 class="np-page-title">Stop the Presses!</h2>
    <p class="np-page-subtitle">We couldn't find that page — but there's plenty of good news on the front page.</p>
    <hr class="np-rule-double" />
    <p style="text-align:center;margin-top:2rem"><a class="np-button" routerLink="/">Read Today's Edition</a></p>
  `
})
export class NotFoundPage {
  constructor() {
    const init = inject(RESPONSE_INIT, { optional: true });
    if (init) init.status = 404;
    const seo = inject(SeoService);
    inject(PendingTasks).run(async () => {
      await inject(SiteService).load();
      seo.set({ title: 'Page Not Found', path: '/', noindex: true });
    });
  }
}

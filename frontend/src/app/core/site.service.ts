import { DOCUMENT, isPlatformBrowser } from '@angular/common';
import { Injectable, PLATFORM_ID, inject, signal } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { HttpClient } from '@angular/common/http';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';
import { PublicApi } from './api.service';
import { PublicSite } from './models';

const FONT_STACKS: Record<string, string> = {
  'UnifrakturMaguntia': "'UnifrakturMaguntia', 'Old English Text MT', serif",
  'Old Standard TT': "'Old Standard TT', Georgia, serif",
  'Playfair Display': "'Playfair Display', Georgia, serif",
  'Libre Baskerville': "'Libre Baskerville', Georgia, serif",
  'EB Garamond': "'EB Garamond', Garamond, Georgia, serif",
  'Georgia': "Georgia, 'Times New Roman', serif"
};

/** Loads the website configuration (resolved by hostname on the server) and exposes it as a signal. */
@Injectable({ providedIn: 'root' })
export class SiteService {
  private api = inject(PublicApi);
  readonly site = signal<PublicSite | null>(null);
  private loading: Promise<PublicSite | null> | null = null;

  load(force = false): Promise<PublicSite | null> {
    if (force) this.loading = null;
    else if (this.site()) return Promise.resolve(this.site());
    this.loading ??= this.api.site().then(s => { this.site.set(s); return s; }).catch(() => null);
    return this.loading;
  }

  /** CSS custom properties that brand the newspaper (colors and fonts are configurable per site). */
  themeStyle(): Record<string, string> {
    const s = this.site();
    if (!s) return {};
    return {
      '--ink': s.primaryColor,
      '--accent': s.secondaryColor,
      '--paper': s.backgroundColor,
      '--font-masthead': FONT_STACKS[s.mastheadFont] ?? FONT_STACKS['UnifrakturMaguntia'],
      '--font-body': FONT_STACKS[s.bodyFont] ?? FONT_STACKS['Libre Baskerville']
    };
  }
}

export interface SeoInput {
  title?: string | null;
  description?: string | null;
  path: string;
  image?: string | null;
  noindex?: boolean;
  jsonLd?: object | null;
}

/** Dynamic titles, meta descriptions, Open Graph, canonical URLs and structured data (rendered on the server). */
@Injectable({ providedIn: 'root' })
export class SeoService {
  private title = inject(Title);
  private meta = inject(Meta);
  private doc = inject(DOCUMENT);
  private sites = inject(SiteService);

  set(input: SeoInput) {
    const site = this.sites.site();
    const siteName = site?.websiteName ?? 'IE Happy News';
    const fullTitle = input.title ? `${input.title} | ${siteName}` : (site?.seo.title || siteName);
    const description = (input.description || site?.seo.description || '').slice(0, 300);
    const base = site?.canonicalBaseUrl ?? '';
    const canonical = base + (input.path || '/');
    // Social networks do not display SVG previews, so an SVG falls back to the site's default image.
    const pageImage = input.image && !/\.svg(\?|$)/i.test(input.image) ? input.image : null;
    const image = pageImage ?? site?.seo.ogImage ?? null;
    const absImage = image ? (image.startsWith('http') ? image : base + image) : null;

    this.title.setTitle(fullTitle);
    this.tag('name', 'description', description);
    if (site?.seo.keywords) this.tag('name', 'keywords', site.seo.keywords);
    this.tag('name', 'robots', input.noindex ? 'noindex, nofollow' : 'index, follow, max-image-preview:large');
    this.tag('property', 'og:site_name', siteName);
    this.tag('property', 'og:type', 'website');
    this.tag('property', 'og:title', fullTitle);
    this.tag('property', 'og:description', description);
    this.tag('property', 'og:url', canonical);
    this.tag('property', 'og:locale', 'en_US');
    this.tag('name', 'twitter:card', absImage ? 'summary_large_image' : 'summary');
    this.tag('name', 'twitter:title', fullTitle);
    this.tag('name', 'twitter:description', description);
    if (absImage) { this.tag('property', 'og:image', absImage); this.tag('name', 'twitter:image', absImage); }
    else { this.meta.removeTag("property='og:image'"); this.meta.removeTag("name='twitter:image'"); }

    let link = this.doc.head.querySelector<HTMLLinkElement>('link[rel="canonical"]');
    if (!link) { link = this.doc.createElement('link'); link.rel = 'canonical'; this.doc.head.appendChild(link); }
    link.href = canonical;

    this.doc.head.querySelectorAll('script[data-seo="jsonld"]').forEach(e => e.remove());
    const graph: object[] = [];
    if (site) {
      graph.push({
        '@type': 'NewsMediaOrganization', '@id': base + '/#org', name: siteName, url: base + '/',
        description: site.seo.description, areaServed: site.geographicArea, slogan: site.tagline,
        email: site.contactEmail, ...(site.logoPath ? { logo: base + site.logoPath } : {})
      });
      graph.push({ '@type': 'WebSite', '@id': base + '/#website', name: siteName, url: base + '/', publisher: { '@id': base + '/#org' }, inLanguage: 'en-US' });
    }
    if (input.jsonLd) graph.push(input.jsonLd);
    if (graph.length) {
      const script = this.doc.createElement('script');
      script.type = 'application/ld+json';
      script.setAttribute('data-seo', 'jsonld');
      script.text = JSON.stringify({ '@context': 'https://schema.org', '@graph': graph }).replace(/</g, '\\u003c');
      this.doc.head.appendChild(script);
    }
  }

  private tag(attr: 'name' | 'property', key: string, content: string) {
    this.meta.updateTag({ [attr]: key, content } as Record<string, string>, `${attr}='${key}'`);
  }
}

/**
 * Privacy-friendly internal analytics. Runs only in the browser, never in the Wire Room or in previews.
 * Page views are recorded on navigation; advertisement impressions are batched when ads become visible.
 */
@Injectable({ providedIn: 'root' })
export class TrackingService {
  private http = inject(HttpClient);
  private router = inject(Router);
  private browser = isPlatformBrowser(inject(PLATFORM_ID));
  private pending = new Set<number>();
  private seen = new Set<string>();
  private timer: ReturnType<typeof setTimeout> | null = null;
  private started = false;

  private get disabled() {
    if (!this.browser) return true;
    const url = this.router.url;
    return url.startsWith('/wire-room') || url.includes('preview=') || (typeof navigator !== 'undefined' && navigator.webdriver === true && !location.search.includes('track=1'));
  }

  start() {
    if (!this.browser || this.started) return;
    this.started = true;
    this.router.events.pipe(filter(e => e instanceof NavigationEnd)).subscribe(e => {
      if (this.disabled) return;
      const path = (e as NavigationEnd).urlAfterRedirects.split('#')[0];
      this.http.post('/api/track/pageview', { path, referrer: document.referrer || null }).subscribe({ error: () => { } });
    });
  }

  adVisible(id: number) {
    if (this.disabled) return;
    const key = `${this.router.url}|${id}`;
    if (this.seen.has(key)) return;
    this.seen.add(key);
    this.pending.add(id);
    this.timer ??= setTimeout(() => this.flush(), 1200);
  }

  private flush() {
    this.timer = null;
    if (!this.pending.size) return;
    const ids = [...this.pending];
    this.pending.clear();
    this.http.post('/api/track/impressions', { advertisementIds: ids, path: this.router.url }).subscribe({ error: () => { } });
  }
}

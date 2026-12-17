import { Component, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { SiteService } from '../core/site.service';

/** The newspaper frame shared by every public page: top bar, masthead, navigation and footer. */
@Component({
  selector: 'np-public-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  host: { class: 'newspaper block', '[style]': 'sites.themeStyle()' },
  template: `
    <a class="skip-link" href="#main">Skip to the news</a>
    <div class="np-page">
      @if (site(); as s) {
        <header>
          <div class="np-topbar" role="presentation">
            <span>{{ s.geographicArea }}</span>
            <span><time [attr.datetime]="s.editionDateIso">{{ s.editionDate }}</time></span>
            <span>{{ s.topBarRightText }}</span>
          </div>

          <div class="np-masthead">
            <div class="np-ear np-ear--left" aria-hidden="true">
              {{ s.volumeLabel }}
              <strong>Good News</strong>
              Every Single Day
            </div>
            <h1 class="np-title">
              <a routerLink="/" [attr.aria-label]="s.websiteName + ' — home'">
                @if (s.logoPath) { <img class="np-title-logo" [src]="s.logoPath" [alt]="s.mastheadText" /> } @else { {{ s.mastheadText }} }
              </a>
            </h1>
            <p class="np-subtitle">{{ s.subtitle }}</p>
            <div class="np-ear np-ear--right" aria-hidden="true">
              Price
              <strong>Free</strong>
              Always &amp; Forever
            </div>
          </div>

          <hr class="np-rule-double" />
          <div class="np-motto">{{ mottoParts(s.tagline)[0] }}@for (part of mottoParts(s.tagline).slice(1); track $index) {<span class="dot" aria-hidden="true">•</span>{{ part }}}</div>
          <hr class="np-rule-double" />

          <nav class="np-nav" aria-label="Sections">
            <button type="button" class="np-nav__toggle" (click)="menuOpen.set(!menuOpen())" [attr.aria-expanded]="menuOpen()" aria-controls="np-nav-list">
              {{ menuOpen() ? '✕ Close Sections' : '☰ Sections' }}
            </button>
            <ul id="np-nav-list" class="np-nav__list" [class.open]="menuOpen()">
              <li><a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Today's Edition</a></li>
              @for (c of s.counties; track c.slug) {
                <li><a [routerLink]="['/section', c.slug]" routerLinkActive="active">{{ c.name }}</a></li>
              }
              @for (c of s.navCategories; track c.slug) {
                <li><a [routerLink]="['/category', c.slug]" routerLinkActive="active">{{ c.name }}</a></li>
              }
              <li><a routerLink="/back-issues" routerLinkActive="active">Back Issues</a></li>
              <li><a routerLink="/submit-story" routerLinkActive="active" class="np-nav__submit">Submit a Happy News Story</a></li>
              <li><a routerLink="/about" routerLinkActive="active">About Us</a></li>
            </ul>
          </nav>
          @if (s.hasDemoContent) {
            <p class="np-demo-flag">Illustrative edition — sample stories for demonstration</p>
          }
        </header>

        <main id="main" tabindex="-1">
          <router-outlet />
        </main>

        <footer class="np-footer">
          <hr class="np-rule-double" />
          <div class="np-footer__grid">
            <div>
              <div class="np-footer__masthead">{{ s.mastheadText }}</div>
              <p>{{ s.footerContent }}</p>
              <p class="mt-2"><em>{{ s.tagline }}</em></p>
            </div>
            <div>
              <h3>The Paper</h3>
              <ul>
                <li><a routerLink="/about">About Us</a></li>
                <li><a routerLink="/submit-story">Submit a Story</a></li>
                <li><a routerLink="/back-issues">Back Issues</a></li>
                <li><a routerLink="/contact">Contact Us</a></li>
                <li><a routerLink="/advertise">Advertise With Us</a></li>
                <li><a routerLink="/privacy">Privacy Policy</a></li>
                <li><a routerLink="/terms">Terms of Use</a></li>
              </ul>
            </div>
            <div class="np-promo">
              <h3>Friends of the Paper</h3>
              <ul>
                @for (p of s.promoLinks; track p.url) {
                  <li><a [href]="p.url" target="_blank" rel="noopener">{{ p.label }}</a>@if (p.description) { <small>{{ p.description }}</small> }</li>
                }
              </ul>
              @if (s.socialLinks.length) {
                <h3 class="mt-3">Follow Along</h3>
                <ul>@for (l of s.socialLinks; track l.url) { <li><a [href]="l.url" target="_blank" rel="noopener me">{{ l.label }}</a></li> }</ul>
              }
            </div>
          </div>
          <hr class="np-rule" />
          <p class="np-footer__bottom">
            © {{ year }} {{ s.websiteName }} · {{ s.geographicArea }}, {{ s.state }} · All stories belong to their original publishers
          </p>
        </footer>
      } @else {
        <p class="np-loading">The presses are warming up…</p>
      }
    </div>
  `
})
export class PublicLayout {
  readonly sites = inject(SiteService);
  readonly site = this.sites.site;
  readonly menuOpen = signal(false);
  readonly year = new Date().getFullYear();

  constructor() {
    this.sites.load();
    inject(Router).events.pipe(filter(e => e instanceof NavigationEnd)).subscribe(() => this.menuOpen.set(false));
  }

  mottoParts(tagline: string): string[] {
    const parts = tagline.split(/(?<=\.)\s+/).map(p => p.trim()).filter(Boolean);
    return parts.length ? parts : [tagline];
  }
}

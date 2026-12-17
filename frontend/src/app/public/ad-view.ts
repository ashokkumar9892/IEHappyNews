import { Component, ElementRef, OnDestroy, afterNextRender, computed, inject, input } from '@angular/core';
import { PublicAd } from '../core/models';
import { TrackingService } from '../core/site.service';

/**
 * A 1960s-style newspaper advertisement. Each template is an original HTML/CSS design;
 * all text and links come from the advertisement record. Impressions are counted once the ad is
 * at least half visible in the browser.
 */
@Component({
  selector: 'np-ad',
  host: { class: 'np-ad-wrap' },
  template: `
    @let a = ad();
    <span class="np-ad-label">Advertisement</span>
    <a [href]="preview() ? null : a.link" target="_blank" rel="noopener sponsored" [class]="'ad ad--' + a.template + (wide() ? ' ad--wide' : '')"
       [attr.aria-label]="'Advertisement: ' + (a.headline || a.advertiser) + ' (opens in a new tab)'">
      @switch (a.template) {
        @case ('Image') {
          @if (a.imageUrl) { <img [src]="a.imageUrl" [alt]="a.altText || a.advertiser" loading="lazy" decoding="async" /> }
        }
        @case ('Radio') {
          <svg class="ad__icon" viewBox="0 0 120 80" aria-hidden="true">
            <rect x="6" y="18" width="108" height="58" rx="10" fill="none" stroke="currentColor" stroke-width="4"/>
            <line x1="40" y1="18" x2="72" y2="2" stroke="currentColor" stroke-width="3"/>
            <circle cx="40" cy="47" r="18" fill="none" stroke="currentColor" stroke-width="3"/>
            <g stroke="currentColor" stroke-width="2">@for (r of grill; track r) { <line [attr.x1]="24" [attr.x2]="56" [attr.y1]="r" [attr.y2]="r"/> }</g>
            <circle cx="88" cy="38" r="8" fill="none" stroke="currentColor" stroke-width="3"/>
            <circle cx="88" cy="60" r="8" fill="none" stroke="currentColor" stroke-width="3"/>
          </svg>
          <p class="ad__headline">{{ a.headline }}</p>
          <div class="ad__call"><span>{{ callLetters() }}</span>@if (dial()) { <span class="dial">{{ dial() }}</span> }</div>
          @if (a.subheadline) { <p class="ad__sub">{{ a.subheadline }}</p> }
          @if (a.body) { <p class="ad__body">{{ a.body }}</p> }
          @if (a.callToAction) { <span class="ad__cta">{{ a.callToAction }}</span> }
          @if (a.displayUrl) { <span class="ad__url">{{ a.displayUrl }}</span> }
        }
        @case ('Bargain') {
          <span class="ad__burst">Great<br>Deals!</span>
          <p class="ad__headline">{{ a.headline }}</p>
          @if (a.subheadline) { <p class="ad__sub">{{ a.subheadline }}</p> }
          @if (a.body) { <p class="ad__body">{{ a.body }}</p> }
          @if (a.callToAction) { <span class="ad__cta">{{ a.callToAction }}</span> }
          @if (a.displayUrl) { <span class="ad__url">{{ a.displayUrl }}</span> }
        }
        @case ('Savings') {
          <p class="ad__headline">{{ a.headline }}@if (a.subheadline) { <em>{{ a.subheadline }}</em> }</p>
          <span class="ad__swash" aria-hidden="true"></span>
          @if (a.body) { <p class="ad__body">{{ a.body }}</p> }
          @if (a.callToAction) { <span class="ad__cta">{{ a.callToAction }} ➜</span> }
          @if (a.displayUrl) { <span class="ad__url">{{ a.displayUrl }}</span> }
        }
        @case ('Coupon') {
          <span class="ad__scissors" aria-hidden="true">✂</span>
          <span class="ad__ribbon">Clip &amp; Save</span>
          <div>
            <p class="ad__headline">{{ a.headline }}</p>
            @if (a.subheadline) { <p class="ad__sub">{{ a.subheadline }}</p> }
            @if (a.body) { <p class="ad__body">{{ a.body }}</p> }
          </div>
          <div class="ad__right">
            @if (a.callToAction) { <span class="ad__cta">{{ a.callToAction }}</span> }
            @if (a.displayUrl) { <span class="ad__url">{{ a.displayUrl }}</span> }
          </div>
        }
        @case ('Announcement') {
          <span class="ad__stars" aria-hidden="true">★ ★ ★</span>
          <div class="ad__inner">
            <div>
              <p class="ad__headline">{{ a.headline }}</p>
              @if (a.subheadline) { <p class="ad__sub">{{ a.subheadline }}</p> }
            </div>
            <div class="ad__right">
              @if (a.body) { <p class="ad__body">{{ a.body }}</p> }
              @if (a.callToAction) { <span class="ad__cta">{{ a.callToAction }}</span> }
              @if (a.displayUrl) { <span class="ad__url">{{ a.displayUrl }}</span> }
            </div>
          </div>
          <span class="ad__stars" aria-hidden="true">★ ★ ★</span>
        }
        @default {
          <span class="ad__orn" aria-hidden="true">❦</span>
          <p class="ad__headline">{{ a.headline }}</p>
          @if (a.subheadline) { <p class="ad__sub">{{ a.subheadline }}</p> }
          @if (a.body) { <p class="ad__body">{{ a.body }}</p> }
          @if (a.callToAction) { <span class="ad__cta">{{ a.callToAction }}</span> }
          @if (a.displayUrl) { <span class="ad__url">{{ a.displayUrl }}</span> }
          <span class="ad__orn" aria-hidden="true">❦</span>
        }
      }
    </a>
  `
})
export class AdView implements OnDestroy {
  readonly ad = input.required<PublicAd>();
  /** Width in columns of the slot holding the ad. */
  readonly span = input(1);
  /** Preview mode (Wire Room): no link, no tracking. */
  readonly preview = input(false);

  readonly grill = [36, 42, 48, 54, 60];
  readonly wide = computed(() => this.span() >= 2);
  readonly callLetters = computed(() => {
    const m = (this.ad().displayUrl || this.ad().advertiser || '').match(/^[A-Za-z]+/);
    return (m?.[0] ?? this.ad().advertiser).toUpperCase().slice(0, 6);
  });
  readonly dial = computed(() => (this.ad().displayUrl || this.ad().advertiser || '').match(/\d+/)?.[0] ?? null);

  private observer: IntersectionObserver | null = null;
  private el = inject(ElementRef<HTMLElement>);
  private tracking = inject(TrackingService);

  constructor() {
    afterNextRender(() => {
      if (this.preview() || typeof IntersectionObserver === 'undefined') return;
      this.observer = new IntersectionObserver(entries => {
        if (entries.some(e => e.isIntersecting)) {
          this.tracking.adVisible(this.ad().id);
          this.observer?.disconnect();
        }
      }, { threshold: 0.5 });
      this.observer.observe(this.el.nativeElement);
    });
  }

  ngOnDestroy() { this.observer?.disconnect(); }
}

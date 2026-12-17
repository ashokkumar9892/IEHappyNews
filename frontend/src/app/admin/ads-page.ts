import { Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AdminApi, problemMessage } from '../core/api.service';
import { Advertisement, PublicAd } from '../core/models';
import { AdView } from '../public/ad-view';
import { ToastService } from './admin-ui';

export function toPublicAd(a: Pick<Advertisement, 'template' | 'advertiserName' | 'headline' | 'subheadline' | 'bodyText' | 'callToAction' | 'displayUrl' | 'imagePath' | 'alternativeText' | 'columnSpan'>, id = 0): PublicAd {
  return {
    id, template: a.template, advertiser: a.advertiserName, headline: a.headline, subheadline: a.subheadline, body: a.bodyText,
    callToAction: a.callToAction, displayUrl: a.displayUrl, imageUrl: a.imagePath, altText: a.alternativeText, link: '#', columnSpan: a.columnSpan
  };
}

@Component({
  selector: 'wr-ads-page',
  imports: [RouterLink, AdView, DecimalPipe, DatePipe],
  template: `
    <div class="mb-4 flex flex-wrap items-end justify-between gap-3">
      <div><h1 class="wr-page-title">Advertisements</h1><p class="wr-muted">Create vintage-style ads, schedule them and switch them on or off without deleting them.</p></div>
      <div class="flex gap-2"><a class="wr-btn" routerLink="/wire-room/layout">Arrange on homepage</a><a class="wr-btn wr-btn-primary" routerLink="/wire-room/advertisements/new">+ Add Advertisement</a></div>
    </div>
    <div class="grid gap-4 md:grid-cols-2 2xl:grid-cols-3">
      @for (a of ads(); track a.advertisementId) {
        <div class="wr-card flex flex-col">
          <div class="mb-3 flex items-start justify-between gap-2">
            <div>
              <a class="font-bold hover:underline" [routerLink]="['/wire-room/advertisements', a.advertisementId]">{{ a.advertisementName }}</a>
              <div class="text-xs text-stone-500">{{ a.advertiserName }} · {{ a.columnSpan }} column{{ a.columnSpan > 1 ? 's' : '' }} · {{ a.template }}</div>
            </div>
            <div class="flex flex-col items-end gap-1">
              <span [class]="'wr-badge wr-badge-' + a.status">{{ a.status }}</span>
              @if (a.onHomepage) { <span class="wr-badge wr-badge-home">On homepage</span> }
            </div>
          </div>
          <div class="newspaper mb-3 flex-1 rounded border border-stone-200 p-3" style="min-height:auto">
            <np-ad [ad]="preview(a)" [span]="a.columnSpan" [preview]="true" />
          </div>
          <div class="mb-3 grid grid-cols-3 gap-2 text-center text-xs">
            <div><div class="text-lg font-black tabular-nums">{{ a.impressions | number }}</div>Impressions</div>
            <div><div class="text-lg font-black tabular-nums">{{ a.clicks | number }}</div>Clicks</div>
            <div><div class="text-lg font-black tabular-nums">{{ a.clickThroughRate }}%</div>Click-through</div>
          </div>
          @if (a.startDate || a.endDate) {
            <p class="mb-2 text-xs text-stone-500">Runs {{ a.startDate ? (a.startDate | date: 'MMM d, y') : 'now' }} – {{ a.endDate ? (a.endDate | date: 'MMM d, y') : 'no end date' }}</p>
          }
          <div class="flex flex-wrap gap-2 border-t pt-3">
            <a class="wr-btn wr-btn-sm" [routerLink]="['/wire-room/advertisements', a.advertisementId]">Edit</a>
            <button class="wr-btn wr-btn-sm" type="button" (click)="toggle(a)">{{ a.isActive ? 'Deactivate' : 'Activate' }}</button>
            <a class="wr-btn wr-btn-sm" [href]="a.destinationUrl" target="_blank" rel="noopener noreferrer">↗ Destination</a>
            <span class="flex-1"></span>
            <button class="wr-btn wr-btn-sm wr-btn-danger" type="button" (click)="remove(a)">Delete</button>
          </div>
        </div>
      } @empty {
        <p class="wr-muted">No advertisements yet.</p>
      }
    </div>
  `
})
export class AdsPage {
  private api = inject(AdminApi);
  private toast = inject(ToastService);
  readonly ads = signal<Advertisement[]>([]);

  constructor() { this.load(); }
  async load() { this.ads.set(await this.api.ads()); }
  preview(a: Advertisement) { return toPublicAd(a, a.advertisementId); }

  async toggle(a: Advertisement) {
    try {
      await this.api.setAdActive(a.advertisementId, !a.isActive);
      this.toast.ok(a.isActive ? 'Advertisement deactivated.' : 'Advertisement activated.');
      this.load();
    } catch (e) { this.toast.error(problemMessage(e)); }
  }

  async remove(a: Advertisement) {
    if (!confirm(`Delete the advertisement "${a.advertisementName}"? Tip: you can deactivate it instead and keep it for later.`)) return;
    try { await this.api.deleteAd(a.advertisementId); this.toast.ok('Advertisement deleted.'); this.load(); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }
}

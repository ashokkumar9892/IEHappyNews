import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AdminApi, problemMessage, problemOf } from '../core/api.service';
import { AD_TEMPLATES, AdvertisementUpsert } from '../core/models';
import { AdView } from '../public/ad-view';
import { ToastService, fromLocalInput, toLocalInput } from './admin-ui';
import { toPublicAd } from './ads-page';

@Component({
  selector: 'wr-ad-editor',
  imports: [FormsModule, RouterLink, AdView],
  template: `
    <a class="wr-btn-link" routerLink="/wire-room/advertisements">← All advertisements</a>
    <h1 class="wr-page-title mb-4">{{ adId() ? 'Edit Advertisement' : 'Add Advertisement' }}</h1>
    <div class="grid gap-5 xl:grid-cols-5">
      <form class="wr-card space-y-4 xl:col-span-3" (ngSubmit)="save()" novalidate>
        <div class="grid gap-4 md:grid-cols-2">
          <div><label class="wr-label" for="name">Advertisement name (internal) *</label><input id="name" class="wr-input" name="name" [(ngModel)]="m.advertisementName" (ngModelChange)="touch()" /></div>
          <div><label class="wr-label" for="adv">Advertiser *</label><input id="adv" class="wr-input" name="adv" [(ngModel)]="m.advertiserName" (ngModelChange)="touch()" /></div>
          <div class="md:col-span-2"><label class="wr-label" for="dest">Destination URL (where a click goes) *</label><input id="dest" class="wr-input" type="url" name="dest" placeholder="https://" [(ngModel)]="m.destinationUrl" /></div>
        </div>

        <div>
          <span class="wr-label">Style</span>
          <div class="grid grid-cols-2 gap-2 md:grid-cols-4">
            @for (t of templates; track t.value) {
              <label class="flex cursor-pointer items-center gap-2 rounded border p-2 text-sm" [class.border-vintage-red]="m.template === t.value" [class.bg-red-50]="m.template === t.value">
                <input type="radio" name="tpl" [value]="t.value" [(ngModel)]="m.template" (ngModelChange)="touch()" /> {{ t.label }}
              </label>
            }
          </div>
        </div>

        <div>
          <span class="wr-label">Width on the page</span>
          <div class="flex gap-4 text-sm">
            @for (s of [1, 2, 3]; track s) { <label class="flex items-center gap-1"><input type="radio" name="span" [value]="s" [(ngModel)]="m.columnSpan" (ngModelChange)="touch()" /> {{ s === 3 ? 'Full width (3 columns)' : s + ' column' + (s > 1 ? 's' : '') }}</label> }
          </div>
        </div>

        @if (m.template === 'Image') {
          <div class="grid gap-4 md:grid-cols-2">
            <div class="md:col-span-2">
              <label class="wr-label">Image (JPG, PNG or WEBP, up to 3 MB)</label>
              <div class="flex items-center gap-2">
                <label class="wr-btn cursor-pointer">Upload image…<input type="file" class="hidden" accept="image/jpeg,image/png,image/webp" (change)="upload($event)" /></label>
                <span class="text-xs text-stone-500">{{ m.imagePath || 'No image yet' }}</span>
              </div>
            </div>
            <div class="md:col-span-2"><label class="wr-label" for="alt">Image description (alt text)</label><input id="alt" class="wr-input" name="alt" [(ngModel)]="m.alternativeText" /></div>
          </div>
        } @else {
          <div class="grid gap-4 md:grid-cols-2">
            <div class="md:col-span-2"><label class="wr-label" for="hl">Headline *</label><input id="hl" class="wr-input" name="hl" maxlength="150" [(ngModel)]="m.headline" (ngModelChange)="touch()" /></div>
            <div class="md:col-span-2"><label class="wr-label" for="sub">Sub-headline</label><input id="sub" class="wr-input" name="sub" maxlength="200" [(ngModel)]="m.subheadline" (ngModelChange)="touch()" /></div>
            <div class="md:col-span-2"><label class="wr-label" for="body">Body text</label><textarea id="body" class="wr-input" name="body" maxlength="600" [(ngModel)]="m.bodyText" (ngModelChange)="touch()"></textarea></div>
            <div><label class="wr-label" for="cta">Button text</label><input id="cta" class="wr-input" name="cta" maxlength="100" [(ngModel)]="m.callToAction" (ngModelChange)="touch()" /></div>
            <div><label class="wr-label" for="durl">Displayed web address</label><input id="durl" class="wr-input" name="durl" maxlength="100" placeholder="KMEN129.com" [(ngModel)]="m.displayUrl" (ngModelChange)="touch()" /></div>
          </div>
        }

        <fieldset class="grid gap-4 rounded border border-stone-200 p-3 md:grid-cols-3">
          <legend class="wr-label px-1">Schedule</legend>
          <div><label class="wr-label" for="start">Start (optional)</label><input id="start" class="wr-input" type="datetime-local" name="start" [(ngModel)]="start" /></div>
          <div><label class="wr-label" for="end">End (optional)</label><input id="end" class="wr-input" type="datetime-local" name="end" [(ngModel)]="end" /></div>
          <div><label class="wr-label" for="order">Rotation order</label><input id="order" class="wr-input" type="number" name="order" [(ngModel)]="m.displayOrder" /></div>
          <label class="flex items-center gap-2 text-sm md:col-span-3"><input type="checkbox" name="active" [(ngModel)]="m.isActive" /> Active (shown on the website)</label>
          @if (!adId()) { <label class="flex items-center gap-2 text-sm md:col-span-3"><input type="checkbox" name="home" [(ngModel)]="m.addToHomepage" /> Place on the homepage automatically</label> }
        </fieldset>

        @if (error()) { <div class="wr-alert wr-alert-err" role="alert">{{ error() }}</div> }
        <div class="flex gap-2 border-t pt-4">
          <button class="wr-btn wr-btn-primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save Advertisement' }}</button>
          <a class="wr-btn" routerLink="/wire-room/advertisements">Cancel</a>
        </div>
      </form>
      <div class="xl:col-span-2">
        <div class="sticky top-4">
          <h2 class="wr-label">Preview</h2>
          <div class="newspaper rounded border border-stone-300 p-4" style="min-height:auto">
            <np-ad [ad]="preview()" [span]="m.columnSpan" [preview]="true" />
          </div>
        </div>
      </div>
    </div>
  `
})
export class AdEditor implements OnInit {
  readonly id = input<string | undefined>(undefined);
  private api = inject(AdminApi);
  private router = inject(Router);
  private toast = inject(ToastService);
  readonly templates = AD_TEMPLATES;
  readonly busy = signal(false);
  readonly error = signal('');
  private readonly version = signal(0);
  readonly adId = computed(() => { const v = this.id(); return v && v !== 'new' ? Number(v) : null; });

  m: AdvertisementUpsert = {
    advertisementName: '', advertiserName: '', template: 'Classic', imagePath: null, alternativeText: null, headline: '', subheadline: null,
    bodyText: null, callToAction: null, displayUrl: null, destinationUrl: '', startDate: null, endDate: null, displayOrder: 50,
    columnSpan: 1, isActive: true, addToHomepage: true
  };
  start = '';
  end = '';

  readonly preview = computed(() => { this.version(); return toPublicAd(this.m); });

  touch() { this.version.update(v => v + 1); }

  async ngOnInit() {
    const id = this.adId();
    if (!id) return;
    const a = await this.api.ad(id);
    this.m = { ...a, addToHomepage: false };
    this.start = toLocalInput(a.startDate);
    this.end = toLocalInput(a.endDate);
    this.touch();
  }

  async upload(event: Event) {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    try {
      const media = await this.api.upload(file, 'advertisement');
      this.m.imagePath = media.url;
      if (!this.m.alternativeText) this.m.alternativeText = this.m.advertiserName;
      this.touch();
      this.toast.ok(`Image uploaded (${media.width}×${media.height}).`);
    } catch (e) { this.toast.error(problemMessage(e)); }
  }

  async save() {
    this.error.set('');
    this.busy.set(true);
    const body: AdvertisementUpsert = { ...this.m, startDate: fromLocalInput(this.start), endDate: fromLocalInput(this.end) };
    try {
      const id = this.adId();
      if (id) await this.api.updateAd(id, body); else await this.api.createAd(body);
      this.toast.ok('Advertisement saved.');
      this.router.navigateByUrl('/wire-room/advertisements');
    } catch (e) {
      this.error.set(problemMessage(e));
      void problemOf(e);
    } finally { this.busy.set(false); }
  }
}

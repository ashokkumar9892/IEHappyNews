import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AdminApi, problemMessage } from '../core/api.service';
import { Category, County, LinkDto, SiteSettings } from '../core/models';
import { SiteService } from '../core/site.service';
import { ToastService } from './admin-ui';

type Tab = 'general' | 'look' | 'pages' | 'links' | 'ads' | 'seo' | 'categories' | 'areas' | 'demo';

@Component({
  selector: 'wr-settings-page',
  imports: [FormsModule],
  template: `
    <h1 class="wr-page-title">Website Settings</h1>
    <p class="wr-muted mb-4">Everything that makes this newspaper yours. Changes appear on the website within a minute.</p>

    <div class="wr-tabs" role="tablist">
      @for (t of tabs; track t.id) {
        <button type="button" role="tab" class="wr-tab" [class.active]="tab() === t.id" [attr.aria-selected]="tab() === t.id" (click)="tab.set(t.id)">{{ t.label }}</button>
      }
    </div>

    @if (m(); as m) {
      @switch (tab()) {
        @case ('general') {
          <div class="wr-card grid gap-4 md:grid-cols-2">
            <div><label class="wr-label" for="wn">Website name</label><input id="wn" class="wr-input" [(ngModel)]="m.websiteName" /></div>
            <div><label class="wr-label" for="mt">Masthead text</label><input id="mt" class="wr-input" [(ngModel)]="m.mastheadText" /></div>
            <div><label class="wr-label" for="tg">Tagline (motto)</label><input id="tg" class="wr-input" [(ngModel)]="m.tagline" /></div>
            <div><label class="wr-label" for="st">Subtitle</label><input id="st" class="wr-input" [(ngModel)]="m.subtitle" /></div>
            <div><label class="wr-label" for="ga">Area served (top bar)</label><input id="ga" class="wr-input" [(ngModel)]="m.geographicArea" /></div>
            <div><label class="wr-label" for="tr">Top bar right-hand text</label><input id="tr" class="wr-input" [(ngModel)]="m.topBarRightText" /></div>
            <div><label class="wr-label" for="stt">State</label><input id="stt" class="wr-input" [(ngModel)]="m.state" /></div>
            <div>
              <label class="wr-label" for="tz">Time zone</label>
              <select id="tz" class="wr-input" [(ngModel)]="m.timeZone">@for (z of timeZones(); track z) { <option [value]="z">{{ z }}</option> }</select>
            </div>
            <div><label class="wr-label" for="ce">Contact email</label><input id="ce" class="wr-input" type="email" [(ngModel)]="m.contactEmail" /></div>
            <div><label class="wr-label" for="ld">Launch date (used for the volume number)</label><input id="ld" class="wr-input" type="date" [ngModel]="m.launchDate.slice(0, 10)" (ngModelChange)="m.launchDate = $event" /></div>
            <div class="md:col-span-2"><label class="wr-label">Web addresses for this newspaper</label><p class="text-sm">{{ m.domains.join(', ') }}</p><p class="wr-help">Domains are added by your technical administrator (see NEW_CUSTOMER_SETUP.md).</p></div>
          </div>
        }
        @case ('look') {
          <div class="wr-card grid gap-4 md:grid-cols-3">
            <div><label class="wr-label" for="pc">Ink colour</label><div class="flex gap-2"><input type="color" [(ngModel)]="m.primaryColor" aria-label="Ink colour picker" /><input id="pc" class="wr-input" [(ngModel)]="m.primaryColor" /></div></div>
            <div><label class="wr-label" for="sc">Accent colour</label><div class="flex gap-2"><input type="color" [(ngModel)]="m.secondaryColor" aria-label="Accent colour picker" /><input id="sc" class="wr-input" [(ngModel)]="m.secondaryColor" /></div></div>
            <div><label class="wr-label" for="bc">Paper colour</label><div class="flex gap-2"><input type="color" [(ngModel)]="m.backgroundColor" aria-label="Paper colour picker" /><input id="bc" class="wr-input" [(ngModel)]="m.backgroundColor" /></div></div>
            <div><label class="wr-label" for="mf">Masthead font</label><select id="mf" class="wr-input" [(ngModel)]="m.mastheadFont">@for (f of mastheadFonts(); track f) { <option [value]="f">{{ f }}</option> }</select></div>
            <div><label class="wr-label" for="bf">Body font</label><select id="bf" class="wr-input" [(ngModel)]="m.bodyFont">@for (f of bodyFonts(); track f) { <option [value]="f">{{ f }}</option> }</select></div>
            <div><label class="wr-label" for="logo">Logo image (optional — replaces the text masthead)</label>
              <div class="flex gap-2"><input id="logo" class="wr-input" [(ngModel)]="m.logoPath" /><label class="wr-btn cursor-pointer">Upload<input type="file" class="hidden" accept="image/png,image/jpeg,image/webp" (change)="upload($event, 'logo')" /></label></div>
            </div>
            <div class="md:col-span-3 rounded border p-4" [style.background]="m.backgroundColor" [style.color]="m.primaryColor">
              <div class="text-center text-4xl" [style.font-family]="'\\'' + m.mastheadFont + '\\', serif'">{{ m.mastheadText }}</div>
              <div class="text-center text-sm italic" [style.color]="m.secondaryColor" [style.font-family]="'\\'' + m.bodyFont + '\\', serif'">{{ m.tagline }}</div>
            </div>
          </div>
        }
        @case ('pages') {
          <div class="wr-card space-y-4">
            <p class="wr-help">Separate paragraphs with a blank line.</p>
            <div><label class="wr-label" for="about">About Us</label><textarea id="about" class="wr-input" rows="6" [(ngModel)]="m.aboutUsContent"></textarea></div>
            <div><label class="wr-label" for="adv">Advertise with us</label><textarea id="adv" class="wr-input" rows="4" [(ngModel)]="m.advertiseContent"></textarea></div>
            <div><label class="wr-label" for="priv">Privacy policy</label><textarea id="priv" class="wr-input" rows="6" [(ngModel)]="m.privacyPolicy"></textarea></div>
            <div><label class="wr-label" for="terms">Terms and conditions</label><textarea id="terms" class="wr-input" rows="6" [(ngModel)]="m.termsAndConditions"></textarea></div>
            <div><label class="wr-label" for="foot">Footer text</label><textarea id="foot" class="wr-input" rows="2" [(ngModel)]="m.footerContent"></textarea></div>
          </div>
        }
        @case ('links') {
          <div class="grid gap-4 lg:grid-cols-2">
            @for (group of linkGroups; track group.key) {
              <div class="wr-card space-y-2">
                <h2 class="wr-card-title">{{ group.title }}</h2>
                @for (l of m[group.key]; track $index; let i = $index) {
                  <div class="grid grid-cols-[1fr_1.4fr_auto] gap-2">
                    <input class="wr-input" placeholder="Label" [(ngModel)]="l.label" [attr.aria-label]="group.title + ' label ' + (i + 1)" />
                    <input class="wr-input" placeholder="https://" [(ngModel)]="l.url" [attr.aria-label]="group.title + ' address ' + (i + 1)" />
                    <button class="wr-btn wr-btn-sm wr-btn-danger" type="button" (click)="m[group.key].splice(i, 1)" aria-label="Remove link">✕</button>
                    @if (group.key === 'promoLinks') { <input class="wr-input col-span-2" placeholder="Short description (optional)" [(ngModel)]="l.description" /> }
                  </div>
                }
                <button class="wr-btn wr-btn-sm" type="button" (click)="m[group.key].push(newLink())">+ Add link</button>
              </div>
            }
          </div>
        }
        @case ('ads') {
          <div class="wr-card grid gap-4 md:grid-cols-2">
            <div><label class="wr-label" for="af">On section pages, show an advertisement after every</label>
              <div class="flex items-center gap-2"><input id="af" class="wr-input w-24" type="number" min="0" max="50" [(ngModel)]="m.adFrequency" /> stories <span class="text-xs text-stone-500">(0 = none)</span></div></div>
            <div>
              <label class="flex items-center gap-2 text-sm font-bold"><input type="checkbox" [(ngModel)]="m.autoArchiveEnabled" /> Move older stories to Back Issues automatically</label>
              <div class="mt-2 flex items-center gap-2 text-sm">after <input class="wr-input w-24" type="number" min="1" max="3650" [(ngModel)]="m.autoArchiveDays" [disabled]="!m.autoArchiveEnabled" aria-label="Days before archiving" /> days</div>
              <p class="wr-help">Off by default. Lead and featured stories are archived the same way.</p>
            </div>
          </div>
        }
        @case ('seo') {
          <div class="wr-card grid gap-4">
            <div><label class="wr-label" for="seot">Search engine title</label><input id="seot" class="wr-input" maxlength="70" [(ngModel)]="m.seoTitle" /><p class="wr-help">{{ m.seoTitle.length }}/70 characters</p></div>
            <div><label class="wr-label" for="seod">Search engine description</label><textarea id="seod" class="wr-input" maxlength="160" [(ngModel)]="m.seoDescription"></textarea><p class="wr-help">{{ m.seoDescription.length }}/160 characters</p></div>
            <div><label class="wr-label" for="seok">Keywords</label><input id="seok" class="wr-input" [(ngModel)]="m.seoKeywords" /></div>
            <div><label class="wr-label" for="og">Social sharing image</label>
              <div class="flex gap-2"><input id="og" class="wr-input" [(ngModel)]="m.ogImagePath" /><label class="wr-btn cursor-pointer">Upload<input type="file" class="hidden" accept="image/png,image/jpeg,image/webp" (change)="upload($event, 'og')" /></label></div>
            </div>
          </div>
        }
        @case ('categories') {
          <div class="wr-card overflow-x-auto">
            <table class="wr-table">
              <thead><tr><th>Name</th><th>Web address</th><th>Order</th><th>In menu</th><th>Active</th><th class="text-right">Stories</th><th></th></tr></thead>
              <tbody>
                @for (c of categories(); track c.categoryId) {
                  <tr>
                    <td><input class="wr-input" [(ngModel)]="c.name" [attr.aria-label]="'Category name ' + c.name" /></td>
                    <td><input class="wr-input" [(ngModel)]="c.slug" aria-label="Web address" /></td>
                    <td><input class="wr-input w-20" type="number" [(ngModel)]="c.displayOrder" aria-label="Order" /></td>
                    <td><input type="checkbox" [(ngModel)]="c.showInNavigation" aria-label="Show in menu" /></td>
                    <td><input type="checkbox" [(ngModel)]="c.isActive" aria-label="Active" /></td>
                    <td class="text-right tabular-nums">{{ c.storyCount }}</td>
                    <td class="whitespace-nowrap text-right">
                      <button class="wr-btn wr-btn-sm" type="button" (click)="saveCategory(c)">Save</button>
                      <button class="wr-btn wr-btn-sm wr-btn-danger" type="button" (click)="deleteCategory(c)">Delete</button>
                    </td>
                  </tr>
                }
                <tr>
                  <td><input class="wr-input" placeholder="New category" [(ngModel)]="newCategory" aria-label="New category name" /></td>
                  <td colspan="5" class="text-xs text-stone-500">The web address is created automatically.</td>
                  <td class="text-right"><button class="wr-btn wr-btn-sm wr-btn-primary" type="button" (click)="addCategory()" [disabled]="!newCategory.trim()">Add</button></td>
                </tr>
              </tbody>
            </table>
          </div>
        }
        @case ('areas') {
          <div class="grid gap-4 lg:grid-cols-2">
            @for (c of counties(); track c.countyId) {
              <div class="wr-card space-y-3">
                <div class="grid grid-cols-[1fr_90px_auto] items-end gap-2">
                  <div><label class="wr-label" [attr.for]="'cn' + c.countyId">County</label><input [id]="'cn' + c.countyId" class="wr-input" [(ngModel)]="c.name" /></div>
                  <div><label class="wr-label" [attr.for]="'co' + c.countyId">Order</label><input [id]="'co' + c.countyId" class="wr-input" type="number" [(ngModel)]="c.displayOrder" /></div>
                  <button class="wr-btn wr-btn-sm" type="button" (click)="saveCounty(c)">Save</button>
                </div>
                <label class="flex items-center gap-2 text-sm"><input type="checkbox" [(ngModel)]="c.isActive" /> Active (shown in the menu)</label>
                <div>
                  <span class="wr-label">Cities</span>
                  <div class="flex flex-wrap gap-1">
                    @for (city of c.cities; track city.cityId) {
                      <button type="button" class="rounded border px-2 py-0.5 text-xs" [class.line-through]="!city.isActive" [class.text-stone-400]="!city.isActive"
                              (click)="toggleCity(c.countyId, city.cityId, city.name, !city.isActive)" [title]="city.isActive ? 'Click to hide' : 'Click to show'">{{ city.name }}</button>
                    }
                  </div>
                  <div class="mt-2 flex gap-2"><input class="wr-input" placeholder="Add a city" #cityInput (keydown.enter)="addCity(c.countyId, cityInput)" [attr.aria-label]="'Add a city to ' + c.name" /><button class="wr-btn wr-btn-sm" type="button" (click)="addCity(c.countyId, cityInput)">Add</button></div>
                </div>
              </div>
            }
            <div class="wr-card">
              <h2 class="wr-card-title">Add a county</h2>
              <div class="flex gap-2"><input class="wr-input" placeholder="County name" [(ngModel)]="newCounty" aria-label="New county name" /><button class="wr-btn wr-btn-primary" type="button" (click)="addCounty()" [disabled]="!newCounty.trim()">Add</button></div>
            </div>
          </div>
        }
        @case ('demo') {
          <div class="wr-card max-w-2xl space-y-3">
            <h2 class="wr-card-title">Demonstration content</h2>
            <p class="text-sm">The site was installed with fictional sample stories (marked “Demonstration”) so you can see how the newspaper looks. They link to example.com placeholders and are <strong>not real news</strong>.</p>
            <p class="text-sm">Before launch, remove them. Your advertisements, settings and real stories are kept.</p>
            <button class="wr-btn wr-btn-red" type="button" (click)="removeDemo()">Remove all demonstration stories</button>
          </div>
        }
      }
      @if (['general', 'look', 'pages', 'links', 'ads', 'seo'].includes(tab())) {
        @if (error()) { <div class="wr-alert wr-alert-err mt-4" role="alert">{{ error() }}</div> }
        <div class="mt-4 flex gap-2"><button class="wr-btn wr-btn-primary" type="button" (click)="save()" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save Settings' }}</button></div>
      }
    } @else {
      <p class="wr-muted">Loading…</p>
    }
  `
})
export class SettingsPage {
  private api = inject(AdminApi);
  private toast = inject(ToastService);
  private site = inject(SiteService);
  readonly tabs: { id: Tab; label: string }[] = [
    { id: 'general', label: 'General' }, { id: 'look', label: 'Look & Feel' }, { id: 'pages', label: 'Pages' }, { id: 'links', label: 'Links' },
    { id: 'ads', label: 'Ads & Archive' }, { id: 'seo', label: 'Search Engines' }, { id: 'categories', label: 'Categories' },
    { id: 'areas', label: 'Counties & Cities' }, { id: 'demo', label: 'Demo Content' }
  ];
  readonly linkGroups: { key: 'promoLinks' | 'socialMediaLinks'; title: string }[] = [
    { key: 'promoLinks', title: 'Promotional links (footer)' }, { key: 'socialMediaLinks', title: 'Social media links' }
  ];
  readonly tab = signal<Tab>('general');
  readonly m = signal<SiteSettings | null>(null);
  readonly categories = signal<Category[]>([]);
  readonly counties = signal<County[]>([]);
  readonly mastheadFonts = signal<string[]>([]);
  readonly bodyFonts = signal<string[]>([]);
  readonly timeZones = signal<string[]>([]);
  readonly busy = signal(false);
  readonly error = signal('');
  newCategory = '';
  newCounty = '';

  constructor() {
    this.api.settings().then(s => this.m.set(s));
    this.api.settingsOptions().then(o => { this.mastheadFonts.set(o.mastheadFonts); this.bodyFonts.set(o.bodyFonts); this.timeZones.set(o.timeZones); });
    this.loadCategories();
    this.api.counties().then(c => this.counties.set(c));
  }

  newLink(): LinkDto { return { label: '', url: '', description: null }; }

  async save() {
    const m = this.m();
    if (!m) return;
    this.busy.set(true);
    this.error.set('');
    try {
      const body = { ...m, promoLinks: m.promoLinks.filter(l => l.label || l.url), socialMediaLinks: m.socialMediaLinks.filter(l => l.label || l.url) };
      this.m.set(await this.api.saveSettings(body));
      this.site.load(true).catch(() => { });
      this.toast.ok('Settings saved.');
    } catch (e) { this.error.set(problemMessage(e)); }
    finally { this.busy.set(false); }
  }

  async upload(event: Event, target: 'logo' | 'og') {
    const file = (event.target as HTMLInputElement).files?.[0];
    const m = this.m();
    if (!file || !m) return;
    try {
      const media = await this.api.upload(file, target);
      if (target === 'logo') m.logoPath = media.url; else m.ogImagePath = media.url;
      this.m.set({ ...m });
      this.toast.ok('Image uploaded — press Save Settings to keep it.');
    } catch (e) { this.toast.error(problemMessage(e)); }
  }

  private async loadCategories() { this.categories.set(await this.api.categories()); }

  async saveCategory(c: Category) {
    try { await this.api.saveCategory(c.categoryId, c); this.toast.ok('Category saved.'); this.loadCategories(); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  async addCategory() {
    try {
      await this.api.saveCategory(null, { name: this.newCategory.trim(), displayOrder: (this.categories().length + 1) * 10, showInNavigation: false, isActive: true });
      this.newCategory = '';
      this.toast.ok('Category added.');
      this.loadCategories();
    } catch (e) { this.toast.error(problemMessage(e)); }
  }

  async deleteCategory(c: Category) {
    if (!confirm(`Delete the category "${c.name}"?${c.storyCount ? ` Its ${c.storyCount} stories will keep working without a category.` : ''}`)) return;
    try { await this.api.deleteCategory(c.categoryId); this.toast.ok('Category deleted.'); this.loadCategories(); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  async saveCounty(c: County) {
    try { this.counties.set(await this.api.saveCounty(c.countyId, c)); this.toast.ok('County saved.'); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  async addCounty() {
    try {
      this.counties.set(await this.api.saveCounty(null, { name: this.newCounty.trim(), displayOrder: (this.counties().length + 1) * 10, isActive: true }));
      this.newCounty = '';
      this.toast.ok('County added.');
    } catch (e) { this.toast.error(problemMessage(e)); }
  }

  async addCity(countyId: number, input: HTMLInputElement) {
    const name = input.value.trim();
    if (!name) return;
    try { this.counties.set(await this.api.saveCity(null, { countyId, name, isActive: true })); input.value = ''; }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  async toggleCity(countyId: number, cityId: number, name: string, isActive: boolean) {
    try { this.counties.set(await this.api.saveCity(cityId, { countyId, name, isActive })); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  async removeDemo() {
    if (!confirm('Remove all demonstration stories now? This cannot be undone.')) return;
    try {
      const r = await this.api.removeDemoContent();
      this.toast.ok(`${r.removed} demonstration stories removed.`);
      this.site.load(true).catch(() => { });
    } catch (e) { this.toast.error(problemMessage(e)); }
  }
}

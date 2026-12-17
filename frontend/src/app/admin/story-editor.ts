import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AdminApi, problemMessage, problemOf } from '../core/api.service';
import { Category, County, DuplicateCheck, HEADLINE_SIZES, HeadlineSize, HeadlineType, PublicStory, SIZE_LABELS, Story, StoryUpsert } from '../core/models';
import { StoryView } from '../public/story-view';
import { ToastService, fromLocalInput, toLocalInput } from './admin-ui';

const DEFAULT_SIZE: Record<HeadlineType, HeadlineSize> = { Lead: 'ExtraLarge', Featured: 'Large', Standard: 'Medium' };

export function emptyStory(): StoryUpsert {
  return {
    headline: '', originalArticleUrl: '', newsSource: '', shortDescription: null, imageUrl: null, imageAltText: null,
    categoryId: null, countyId: null, cityId: null, headlineType: 'Standard', fontSize: 'Medium', isFeatured: false,
    publishAction: 'PublishNow', scheduledDate: null, articleDate: null, submittedBy: null, showContributorName: false,
    addToHomepage: true, confirmDuplicate: false
  };
}

@Component({
  selector: 'wr-story-editor',
  imports: [FormsModule, RouterLink, StoryView, DatePipe],
  template: `
    <div class="mb-4 flex flex-wrap items-end justify-between gap-3">
      <div>
        <a class="wr-btn-link" routerLink="/wire-room/stories">← All stories</a>
        <h1 class="wr-page-title">{{ storyId() ? 'Edit News Story' : 'Add News Story' }}</h1>
        @if (existing(); as e) {
          <p class="wr-muted">Status: <span [class]="'wr-badge wr-badge-' + e.status">{{ e.status }}</span>
            · Last changed {{ e.modifiedDate | date: 'MMM d, y h:mm a' }}@if (e.modifiedBy) { by {{ e.modifiedBy }} }</p>
        }
      </div>
    </div>

    <div class="grid gap-5 xl:grid-cols-5">
      <form class="wr-card space-y-4 xl:col-span-3" (ngSubmit)="save()" novalidate>
        <div>
          <label class="wr-label" for="url">Original article URL *</label>
          <input id="url" class="wr-input" name="url" type="url" required placeholder="https://" [(ngModel)]="m.originalArticleUrl" (blur)="checkUrl()" />
          @if (dup(); as d) {
            @if (d.isDuplicate) {
              <div class="mt-2" [class]="d.isBlocking ? 'wr-alert wr-alert-err' : 'wr-alert wr-alert-warn'" role="alert">
                <strong>{{ d.message }}</strong>
                <ul class="mt-1 list-disc pl-5 text-xs">
                  @for (match of d.matches; track $index) {
                    <li>@if (match.id) { <a class="underline" [routerLink]="['/wire-room/stories', match.id]">{{ match.headline }}</a> } @else { {{ match.headline }} }
                      — {{ match.status }}@if (match.date) { , {{ match.date | date: 'MMM d, y' }} }</li>
                  }
                </ul>
                @if (!d.isBlocking) {
                  <label class="mt-2 flex items-center gap-2 text-xs"><input type="checkbox" name="confirmDup" [(ngModel)]="m.confirmDuplicate" /> I understand — publish it again anyway</label>
                }
              </div>
            } @else if (m.originalArticleUrl) {
              <p class="wr-help text-green-700">✓ This article has not been published before.</p>
            }
          }
          @if (errors()['originalArticleUrl'] || errors()['url']) { <p class="wr-error">{{ errors()['originalArticleUrl'] || errors()['url'] }}</p> }
        </div>

        <div>
          <label class="wr-label" for="headline">Headline *</label>
          <textarea id="headline" class="wr-input !min-h-0 font-bold" rows="2" name="headline" maxlength="300" [(ngModel)]="m.headline" (ngModelChange)="touch()"></textarea>
          @if (errors()['headline']) { <p class="wr-error">{{ errors()['headline'] }}</p> }
        </div>

        <div class="grid gap-4 md:grid-cols-2">
          <div>
            <label class="wr-label" for="source">News source *</label>
            <input id="source" class="wr-input" name="source" maxlength="150" placeholder="e.g. The Press-Enterprise" [(ngModel)]="m.newsSource" (ngModelChange)="touch()" />
            @if (errors()['newsSource']) { <p class="wr-error">{{ errors()['newsSource'] }}</p> }
          </div>
          <div>
            <label class="wr-label" for="category">Category</label>
            <select id="category" class="wr-input" name="category" [(ngModel)]="m.categoryId" (ngModelChange)="touch()">
              <option [ngValue]="null">— None —</option>
              @for (c of categories(); track c.categoryId) { <option [ngValue]="c.categoryId">{{ c.name }}</option> }
            </select>
          </div>
          <div>
            <label class="wr-label" for="county">County</label>
            <select id="county" class="wr-input" name="county" [(ngModel)]="m.countyId" (ngModelChange)="m.cityId = null; touch()">
              <option [ngValue]="null">— None —</option>
              @for (c of counties(); track c.countyId) { <option [ngValue]="c.countyId">{{ c.name }}</option> }
            </select>
          </div>
          <div>
            <label class="wr-label" for="city">City</label>
            <select id="city" class="wr-input" name="city" [(ngModel)]="m.cityId" (ngModelChange)="touch()">
              <option [ngValue]="null">— None —</option>
              @for (c of cities(); track c.cityId) { <option [ngValue]="c.cityId">{{ c.name }}</option> }
            </select>
          </div>
        </div>

        <div>
          <label class="wr-label" for="desc">Short description <span class="normal-case text-stone-400">(optional — your own words, one or two sentences)</span></label>
          <textarea id="desc" class="wr-input" name="desc" maxlength="1000" [(ngModel)]="m.shortDescription" (ngModelChange)="touch()"></textarea>
        </div>

        <fieldset class="rounded border border-stone-200 p-3">
          <legend class="wr-label px-1">Headline placement</legend>
          <div class="grid gap-2 md:grid-cols-3">
            @for (t of types; track t.value) {
              <label class="flex cursor-pointer items-start gap-2 rounded border p-2 text-sm" [class.border-vintage-red]="m.headlineType === t.value" [class.bg-red-50]="m.headlineType === t.value">
                <input type="radio" name="type" [value]="t.value" [(ngModel)]="m.headlineType" (ngModelChange)="typeChanged()" />
                <span><strong>{{ t.label }}</strong><br><span class="text-xs text-stone-500">{{ t.help }}</span></span>
              </label>
            }
          </div>
          <div class="mt-3 flex flex-wrap items-center gap-3">
            <span class="wr-label !mb-0">Headline size</span>
            @for (s of sizes; track s) {
              <label class="flex items-center gap-1 text-sm"><input type="radio" name="size" [value]="s" [(ngModel)]="m.fontSize" (ngModelChange)="touch()" /> {{ sizeLabels[s] }}</label>
            }
          </div>
          <label class="mt-3 flex items-center gap-2 text-sm"><input type="checkbox" name="featured" [(ngModel)]="m.isFeatured" /> Mark as a featured story</label>
          @if (!storyId()) {
            <label class="mt-1 flex items-center gap-2 text-sm"><input type="checkbox" name="home" [(ngModel)]="m.addToHomepage" /> Place on the homepage automatically when published</label>
          }
        </fieldset>

        <details class="rounded border border-stone-200 p-3" [open]="!!m.imageUrl || !!m.submittedBy">
          <summary class="cursor-pointer text-sm font-bold">Photo, dates and contributor (optional)</summary>
          <div class="mt-3 grid gap-4 md:grid-cols-2">
            <div class="md:col-span-2">
              <label class="wr-label" for="img">Image</label>
              <div class="flex gap-2">
                <input id="img" class="wr-input" name="img" placeholder="Upload, or paste an https:// image you are licensed to use" [(ngModel)]="m.imageUrl" (ngModelChange)="touch()" />
                <label class="wr-btn cursor-pointer whitespace-nowrap">Upload…<input type="file" class="hidden" accept="image/jpeg,image/png,image/webp" (change)="upload($event)" /></label>
              </div>
              <p class="wr-help">Use your own or licensed photos only. Do not copy photos from news websites.</p>
            </div>
            <div><label class="wr-label" for="alt">Image description (alt text)</label><input id="alt" class="wr-input" name="alt" [(ngModel)]="m.imageAltText" /></div>
            <div><label class="wr-label" for="adate">Original article date</label><input id="adate" class="wr-input" type="date" name="adate" [(ngModel)]="articleDate" /></div>
            <div><label class="wr-label" for="by">Submitted by</label><input id="by" class="wr-input" name="by" maxlength="100" [(ngModel)]="m.submittedBy" (ngModelChange)="touch()" /></div>
            <label class="flex items-center gap-2 self-end pb-2 text-sm"><input type="checkbox" name="showby" [(ngModel)]="m.showContributorName" (ngModelChange)="touch()" /> Show contributor's name</label>
          </div>
        </details>

        <fieldset class="rounded border border-stone-200 p-3">
          <legend class="wr-label px-1">Publishing</legend>
          <div class="flex flex-wrap gap-4 text-sm">
            <label class="flex items-center gap-1"><input type="radio" name="pub" value="PublishNow" [(ngModel)]="m.publishAction" /> Publish now</label>
            <label class="flex items-center gap-1"><input type="radio" name="pub" value="Schedule" [(ngModel)]="m.publishAction" /> Schedule</label>
            <label class="flex items-center gap-1"><input type="radio" name="pub" value="Draft" [(ngModel)]="m.publishAction" /> Save as draft</label>
          </div>
          @if (m.publishAction === 'Schedule') {
            <div class="mt-2 max-w-xs"><label class="wr-label" for="sched">Publish on</label><input id="sched" class="wr-input" type="datetime-local" name="sched" [(ngModel)]="scheduled" /></div>
            @if (errors()['scheduledDate']) { <p class="wr-error">{{ errors()['scheduledDate'] }}</p> }
          }
        </fieldset>

        @if (errors()['form']) { <div class="wr-alert wr-alert-err" role="alert">{{ errors()['form'] }}</div> }

        <div class="flex flex-wrap gap-2 border-t pt-4">
          <button class="wr-btn wr-btn-primary" type="submit" [disabled]="busy() || !!dup()?.isBlocking">{{ busy() ? 'Saving…' : saveLabel() }}</button>
          <a class="wr-btn" routerLink="/wire-room/stories">Cancel</a>
          @if (existing(); as e) {
            <span class="flex-1"></span>
            @if (e.status === 'Published' || e.status === 'Scheduled') { <button class="wr-btn" type="button" (click)="action('archive')">Archive</button> }
            @if (e.status === 'Archived') { <button class="wr-btn" type="button" (click)="action('restore')">Restore</button> }
            <button class="wr-btn wr-btn-danger" type="button" (click)="remove()">Delete</button>
          }
        </div>
      </form>

      <div class="xl:col-span-2">
        <div class="sticky top-4 space-y-3">
          <h2 class="wr-label">Preview</h2>
          <div class="newspaper rounded border border-stone-300 p-4" style="min-height:auto">
            @if (preview(); as p) {
              <np-story [story]="p" [size]="m.fontSize" [span]="m.headlineType === 'Lead' ? 3 : m.headlineType === 'Featured' ? 2 : 1" />
            }
          </div>
          <p class="wr-help">Shown at the selected size. Final width depends on where the story sits in the homepage layout.</p>
          @if (m.originalArticleUrl && !dup()?.isBlocking) {
            <a class="wr-btn wr-btn-sm" [href]="m.originalArticleUrl" target="_blank" rel="noopener noreferrer">↗ Open original article</a>
          }
        </div>
      </div>
    </div>
  `
})
export class StoryEditor implements OnInit {
  readonly id = input<string | undefined>(undefined);
  private api = inject(AdminApi);
  private router = inject(Router);
  private toast = inject(ToastService);

  readonly sizes = HEADLINE_SIZES;
  readonly sizeLabels = SIZE_LABELS;
  readonly types: { value: HeadlineType; label: string; help: string }[] = [
    { value: 'Lead', label: 'Lead story', help: 'Full width, largest headline' },
    { value: 'Featured', label: 'Featured', help: 'Two columns wide' },
    { value: 'Standard', label: 'Standard', help: 'One column' }
  ];

  readonly categories = signal<Category[]>([]);
  readonly counties = signal<County[]>([]);
  readonly existing = signal<Story | null>(null);
  readonly dup = signal<DuplicateCheck | null>(null);
  readonly busy = signal(false);
  readonly errors = signal<Record<string, string>>({});
  private readonly version = signal(0);

  m: StoryUpsert = emptyStory();
  scheduled = '';
  articleDate = '';

  readonly storyId = computed(() => {
    const v = this.id();
    return v && v !== 'new' ? Number(v) : null;
  });

  readonly cities = computed(() => {
    this.version();
    return this.counties().find(c => c.countyId === this.m.countyId)?.cities.filter(c => c.isActive) ?? [];
  });

  readonly saveLabel = computed(() => {
    this.version();
    return this.m.publishAction === 'Draft' ? 'Save Draft' : this.m.publishAction === 'Schedule' ? 'Schedule Story' : (this.existing()?.status === 'Published' ? 'Save Changes' : 'Publish Story');
  });

  readonly preview = computed<PublicStory>(() => {
    this.version();
    const county = this.counties().find(c => c.countyId === this.m.countyId);
    return {
      id: 0, headline: this.m.headline || 'Your headline will appear here', link: this.m.originalArticleUrl || '#',
      source: this.m.newsSource || 'News Source', description: this.m.shortDescription, imageUrl: this.m.imageUrl, imageAlt: this.m.imageAltText,
      category: this.categories().find(c => c.categoryId === this.m.categoryId)?.name ?? null, categorySlug: null,
      county: county?.name ?? null, city: county?.cities.find(c => c.cityId === this.m.cityId)?.name ?? null,
      publishedDate: new Date().toISOString(), articleDate: null,
      submittedBy: this.m.showContributorName ? this.m.submittedBy : null, headlineType: this.m.headlineType, size: this.m.fontSize, isDemo: false
    };
  });

  constructor() {
    Promise.all([this.api.categories(), this.api.counties()]).then(([cats, counties]) => {
      this.categories.set(cats.filter(c => c.isActive));
      this.counties.set(counties.filter(c => c.isActive));
    });
  }

  ngOnInit() { this.loadStory(); }

  touch() { this.version.update(v => v + 1); }

  private async loadStory() {
    const id = this.storyId();
    if (!id) return;
    try {
      const s = await this.api.story(id);
      this.existing.set(s);
      this.m = {
        headline: s.headline, originalArticleUrl: s.originalArticleUrl, newsSource: s.newsSource, shortDescription: s.shortDescription,
        imageUrl: s.imageUrl, imageAltText: s.imageAltText, categoryId: s.categoryId, countyId: s.countyId, cityId: s.cityId,
        headlineType: s.headlineType, fontSize: s.fontSize, isFeatured: s.isFeatured,
        publishAction: s.status === 'Draft' ? 'Draft' : s.status === 'Scheduled' ? 'Schedule' : 'PublishNow',
        scheduledDate: s.status === 'Scheduled' ? s.publishedDate : null, articleDate: s.articleDate,
        submittedBy: s.submittedBy, showContributorName: s.showContributorName, addToHomepage: true, confirmDuplicate: false
      };
      this.scheduled = s.status === 'Scheduled' ? toLocalInput(s.publishedDate) : '';
      this.articleDate = s.articleDate ? s.articleDate.slice(0, 10) : '';
      this.touch();
    } catch (e) {
      this.toast.error(problemMessage(e));
      this.router.navigateByUrl('/wire-room/stories');
    }
  }

  typeChanged() {
    this.m.fontSize = DEFAULT_SIZE[this.m.headlineType];
    this.touch();
  }

  async checkUrl() {
    const url = this.m.originalArticleUrl.trim();
    this.touch();
    if (!url) { this.dup.set(null); return; }
    try {
      this.dup.set(await this.api.checkUrl(url, this.storyId()));
      this.errors.update(e => ({ ...e, originalArticleUrl: '', url: '' }));
    } catch (e) {
      this.dup.set(null);
      this.errors.update(x => ({ ...x, originalArticleUrl: problemMessage(e) }));
    }
  }

  async upload(event: Event) {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    try {
      const media = await this.api.upload(file, 'story');
      this.m.imageUrl = media.url;
      this.touch();
      this.toast.ok('Image uploaded.');
    } catch (e) { this.toast.error(problemMessage(e)); }
  }

  async save() {
    const errs: Record<string, string> = {};
    if (!this.m.originalArticleUrl.trim()) errs['originalArticleUrl'] = 'Paste the link to the original article.';
    if (!this.m.headline.trim()) errs['headline'] = 'Enter a headline.';
    if (!this.m.newsSource.trim()) errs['newsSource'] = 'Enter the name of the news source.';
    if (this.m.publishAction === 'Schedule' && !this.scheduled) errs['scheduledDate'] = 'Choose when to publish.';
    this.errors.set(errs);
    if (Object.keys(errs).length) return;

    const body: StoryUpsert = {
      ...this.m,
      scheduledDate: this.m.publishAction === 'Schedule' ? fromLocalInput(this.scheduled) : null,
      articleDate: this.articleDate ? new Date(this.articleDate + 'T12:00:00').toISOString() : null
    };
    this.busy.set(true);
    try {
      const id = this.storyId();
      const saved = id ? await this.api.updateStory(id, body) : await this.api.createStory(body);
      this.toast.ok(saved.status === 'Published' ? 'Story published.' : saved.status === 'Scheduled' ? 'Story scheduled.' : 'Story saved.');
      this.router.navigateByUrl('/wire-room/stories');
    } catch (e) {
      const p = problemOf(e);
      if (p?.duplicate) { this.dup.set(p.duplicate); this.touch(); }
      const field = p?.errors ? Object.keys(p.errors)[0] : null;
      this.errors.set({ [field && field !== 'email' ? field : 'form']: problemMessage(e) });
    } finally {
      this.busy.set(false);
    }
  }

  async action(a: 'archive' | 'restore') {
    const id = this.storyId();
    if (!id) return;
    try {
      this.existing.set(await this.api.storyAction(id, a));
      this.toast.ok(a === 'archive' ? 'Moved to Back Issues.' : 'Story restored.');
    } catch (e) { this.toast.error(problemMessage(e)); }
  }

  async remove() {
    const id = this.storyId();
    if (!id || !confirm('Delete this story? It can be restored later from the Deleted tab.')) return;
    try {
      await this.api.deleteStory(id);
      this.toast.ok('Story deleted.');
      this.router.navigateByUrl('/wire-room/stories');
    } catch (e) { this.toast.error(problemMessage(e)); }
  }
}

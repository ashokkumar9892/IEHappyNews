import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AdminApi, problemMessage, problemOf } from '../core/api.service';
import { Category, County, HEADLINE_SIZES, HeadlineType, Paged, SIZE_LABELS, Submission, SubmissionAttachment, SubmissionCounts, SubmissionStatus } from '../core/models';
import { fileSize } from '../public/submission-files';
import { ToastService } from './admin-ui';
import { emptyStory } from './story-editor';

@Component({
  selector: 'wr-submissions-page',
  imports: [FormsModule, DatePipe, RouterLink],
  template: `
    <h1 class="wr-page-title">Reader Submissions</h1>
    <p class="wr-muted mb-4">Nothing is published automatically. Review each link or attachment, then approve, reject, mark as spam or publish it as a story.</p>

    <div class="wr-tabs" role="tablist">
      @for (t of tabs; track t) {
        <button type="button" role="tab" class="wr-tab" [class.active]="status() === t" (click)="setStatus(t)">{{ t }} @if (counts(); as c) { <span class="text-xs text-stone-400">({{ countFor(c, t) }})</span> }</button>
      }
    </div>

    <div class="grid gap-4 xl:grid-cols-5">
      <div class="space-y-2 xl:col-span-2">
        @for (s of list()?.items ?? []; track s.submissionId) {
          <button type="button" class="wr-card block w-full p-3 text-left hover:border-stone-500" [class.!border-vintage-red]="selected()?.submissionId === s.submissionId" (click)="select(s)">
            <div class="flex items-start justify-between gap-2">
              <div class="font-bold" style="font-family:'Playfair Display',Georgia,serif">{{ s.suggestedHeadline || s.sourceHost || 'Reader’s own work' }}</div>
              <span [class]="'wr-badge wr-badge-' + s.status">{{ s.status }}</span>
            </div>
            <div class="mt-1 text-xs text-stone-500">{{ s.sourceHost || 'No link' }} · {{ s.createdDate | date: 'MMM d, h:mm a' }}@if (s.contributorName) { · from {{ s.contributorName }} }@if (s.attachments.length) { · 📎 {{ s.attachments.length }} }</div>
            @if (s.duplicate.isDuplicate) { <div class="mt-1 text-xs font-semibold text-red-700">⚠ {{ s.duplicate.message }}</div> }
          </button>
        } @empty {
          <div class="wr-card text-center text-stone-500">No {{ status().toLowerCase() }} submissions.</div>
        }
        @if (list(); as l) {
          @if (l.total > l.pageSize) {
            <div class="flex justify-between text-sm">
              <button class="wr-btn wr-btn-sm" type="button" [disabled]="l.page <= 1" (click)="load(l.page - 1)">‹ Previous</button>
              <button class="wr-btn wr-btn-sm" type="button" [disabled]="l.page * l.pageSize >= l.total" (click)="load(l.page + 1)">Next ›</button>
            </div>
          }
        }
      </div>

      <div class="xl:col-span-3">
        @if (selected(); as s) {
          <div class="wr-card space-y-4">
            <div class="flex flex-wrap items-start justify-between gap-2">
              <div>
                <div class="text-xs uppercase tracking-wider text-stone-500">Submission #{{ s.submissionId }} · {{ s.createdDate | date: 'MMM d, y h:mm a' }}</div>
                @if (s.originalUrl) {
                <a class="break-all text-sm font-semibold text-vintage-red underline" [href]="s.originalUrl" target="_blank" rel="noopener noreferrer nofollow">{{ s.originalUrl }}</a>
                <p class="wr-help">Opens on <strong>{{ s.sourceHost }}</strong> in a new tab. Make sure it is a real, free-to-read, positive local story.</p>
                } @else {
                  <p class="text-sm font-semibold">No article link: the reader sent their own work.</p>
                }
              </div>
              <span [class]="'wr-badge wr-badge-' + s.status">{{ s.status }}</span>
            </div>
            @if (s.comments) { <blockquote class="border-l-4 border-stone-300 pl-3 text-sm italic">“{{ s.comments }}”</blockquote> }
            @if (s.attachments.length) {
              <div>
                <div class="wr-label">Attachments</div>
                <ul class="space-y-2">
                  @for (a of s.attachments; track a.id) {
                    <li class="flex flex-wrap items-center gap-3 rounded border border-stone-200 p-2 text-sm">
                      @if (a.isImage) { <a [href]="a.url" target="_blank" rel="noopener"><img class="h-24 w-32 object-contain" [src]="a.url" [alt]="'Photo from the reader: ' + a.fileName" /></a> }
                      <div class="min-w-0 flex-1">
                        <a class="break-all font-semibold text-vintage-red underline" [href]="a.url" target="_blank" rel="noopener">{{ a.isImage ? a.fileName : 'Download ' + a.fileName }}</a>
                        <div class="text-xs text-stone-500">{{ size(a.sizeBytes) }}@if (a.isImage) { · {{ a.width }}×{{ a.height }} }</div>
                        @if (a.isImage && s.status !== 'Published') {
                          <label class="mt-1 flex items-center gap-2"><input type="checkbox" [name]="'photo' + a.id" [ngModel]="f.photoId === a.id" (ngModelChange)="f.photoId = $event ? a.id : null" /> Print this photo with the story</label>
                        }
                      </div>
                      <button class="wr-btn wr-btn-sm" type="button" (click)="deleteFile(a)" [disabled]="busy()" [attr.aria-label]="'Delete ' + a.fileName">Delete file</button>
                    </li>
                  }
                </ul>
                <p class="wr-help">Only signed-in editors can see these files. They come from a reader and are not virus-checked, so open documents with care.</p>
              </div>
            }
            <p class="text-sm">Contributor: <strong>{{ s.contributorName || 'Anonymous' }}</strong>@if (s.contributorName) { — {{ s.allowNameDisplay ? 'may be credited' : 'do not print name' }} }</p>
            @if (s.duplicate.isDuplicate) { <div class="wr-alert wr-alert-err">{{ s.duplicate.message }}</div> }
            @if (s.storyId) { <div class="wr-alert wr-alert-info">Published as <a class="wr-btn-link" [routerLink]="['/wire-room/stories', s.storyId]">story #{{ s.storyId }}</a>.</div> }

            @if (s.status !== 'Published') {
              <div class="grid gap-3 md:grid-cols-2">
                @if (!s.originalUrl) {
                  <div class="md:col-span-2">
                    <label class="wr-label" for="s-url">Article link</label>
                    <input id="s-url" class="wr-input" type="url" name="url" placeholder="https://" [(ngModel)]="f.articleUrl" />
                    <p class="wr-help">Every headline links to a web page. To print this story, first put the full text online, then paste its address here.</p>
                  </div>
                }
                <div class="md:col-span-2"><label class="wr-label" for="s-hl">Headline</label><textarea id="s-hl" rows="2" class="wr-input !min-h-0 font-bold" name="hl" [(ngModel)]="f.headline"></textarea></div>
                <div><label class="wr-label" for="s-src">News source</label><input id="s-src" class="wr-input" name="src" [(ngModel)]="f.newsSource" /></div>
                <div>
                  <label class="wr-label" for="s-cat">Category</label>
                  <select id="s-cat" class="wr-input" name="cat" [(ngModel)]="f.categoryId"><option [ngValue]="null">— None —</option>@for (c of categories(); track c.categoryId) { <option [ngValue]="c.categoryId">{{ c.name }}</option> }</select>
                </div>
                <div>
                  <label class="wr-label" for="s-county">County</label>
                  <select id="s-county" class="wr-input" name="county" [(ngModel)]="f.countyId" (ngModelChange)="f.cityId = null; bump()"><option [ngValue]="null">— None —</option>@for (c of counties(); track c.countyId) { <option [ngValue]="c.countyId">{{ c.name }}</option> }</select>
                </div>
                <div>
                  <label class="wr-label" for="s-city">City</label>
                  <select id="s-city" class="wr-input" name="city" [(ngModel)]="f.cityId"><option [ngValue]="null">— None —</option>@for (c of cities(); track c.cityId) { <option [ngValue]="c.cityId">{{ c.name }}</option> }</select>
                </div>
                <div class="md:col-span-2"><label class="wr-label" for="s-desc">Short description (optional)</label><textarea id="s-desc" class="wr-input" name="desc" [(ngModel)]="f.description"></textarea></div>
                <div>
                  <label class="wr-label" for="s-type">Placement</label>
                  <select id="s-type" class="wr-input" name="type" [(ngModel)]="f.headlineType"><option value="Standard">Standard (1 column)</option><option value="Featured">Featured (2 columns)</option><option value="Lead">Lead (full width)</option></select>
                </div>
                <div>
                  <label class="wr-label" for="s-size">Headline size</label>
                  <select id="s-size" class="wr-input" name="size" [(ngModel)]="f.fontSize">@for (z of sizes; track z) { <option [value]="z">{{ sizeLabels[z] }}</option> }</select>
                </div>
                <label class="flex items-center gap-2 text-sm md:col-span-2"><input type="checkbox" name="credit" [(ngModel)]="f.credit" [disabled]="!s.contributorName" /> Credit “Submitted by {{ s.contributorName || '…' }}”</label>
                <div class="md:col-span-2"><label class="wr-label" for="s-notes">Internal notes (never shown publicly)</label><textarea id="s-notes" class="wr-input" name="notes" [(ngModel)]="f.notes"></textarea></div>
              </div>
              @if (error()) { <div class="wr-alert wr-alert-err" role="alert">{{ error() }}</div> }
              <div class="flex flex-wrap gap-2 border-t pt-3">
                <button class="wr-btn wr-btn-primary" type="button" (click)="publish()" [disabled]="busy() || s.duplicate.isBlocking || s.status === 'Spam'">Publish as Story</button>
                <button class="wr-btn" type="button" (click)="save()" [disabled]="busy()">Save edits</button>
                @if (s.status !== 'Approved') { <button class="wr-btn" type="button" (click)="setStatus2('Approved')" [disabled]="busy()">Approve (publish later)</button> }
                @if (s.status !== 'Rejected') { <button class="wr-btn" type="button" (click)="setStatus2('Rejected')" [disabled]="busy()">Reject</button> }
                @if (s.status !== 'Spam') { <button class="wr-btn wr-btn-danger" type="button" (click)="setStatus2('Spam')" [disabled]="busy()">Mark as spam</button> }
                @if (s.status !== 'Pending') { <button class="wr-btn" type="button" (click)="setStatus2('Pending')" [disabled]="busy()">Back to pending</button> }
              </div>
            }
          </div>
        } @else {
          <div class="wr-card text-center text-stone-500">Select a submission to review it.</div>
        }
      </div>
    </div>
  `
})
export class SubmissionsPage {
  private api = inject(AdminApi);
  private toast = inject(ToastService);
  readonly tabs: SubmissionStatus[] = ['Pending', 'Approved', 'Published', 'Rejected', 'Spam'];
  readonly sizes = HEADLINE_SIZES;
  readonly sizeLabels = SIZE_LABELS;
  readonly size = fileSize;
  readonly status = signal<SubmissionStatus>('Pending');
  readonly list = signal<Paged<Submission> | null>(null);
  readonly counts = signal<SubmissionCounts | null>(null);
  readonly selected = signal<Submission | null>(null);
  readonly categories = signal<Category[]>([]);
  readonly counties = signal<County[]>([]);
  readonly busy = signal(false);
  readonly error = signal('');
  private readonly version = signal(0);
  f = this.blank();

  readonly cities = computed(() => { this.version(); return this.counties().find(c => c.countyId === this.f.countyId)?.cities ?? []; });

  constructor() {
    this.api.categories().then(c => this.categories.set(c.filter(x => x.isActive)));
    this.api.counties().then(c => this.counties.set(c));
    this.load(1);
  }

  private blank() {
    return { headline: '', newsSource: '', categoryId: null as number | null, countyId: null as number | null, cityId: null as number | null,
      description: '', headlineType: 'Standard' as HeadlineType, fontSize: 'Medium' as const as string, credit: false, notes: '', articleUrl: '', photoId: null as number | null };
  }

  bump() { this.version.update(v => v + 1); }
  countFor(c: SubmissionCounts, t: SubmissionStatus) { return c[t.toLowerCase() as keyof SubmissionCounts]; }
  setStatus(t: SubmissionStatus) { this.status.set(t); this.selected.set(null); this.load(1); }

  async load(page: number) {
    this.list.set(await this.api.submissions(this.status(), page));
    this.counts.set(await this.api.submissionCounts());
  }

  select(s: Submission) {
    this.selected.set(s);
    this.error.set('');
    this.f = {
      headline: s.editedHeadline || s.suggestedHeadline || '', newsSource: s.newsSource || '', categoryId: s.categoryId, countyId: s.countyId,
      cityId: s.cityId, description: '', headlineType: 'Standard', fontSize: 'Medium', credit: s.allowNameDisplay, notes: s.adminNotes || '',
      articleUrl: '', photoId: null
    };
    this.bump();
  }

  private async refresh(updated: Submission | null) {
    await this.load(this.list()?.page ?? 1);
    this.selected.set(updated && updated.status === this.status() ? updated : null);
  }

  async save() {
    const s = this.selected();
    if (!s) return;
    this.busy.set(true);
    try {
      const u = await this.api.updateSubmission(s.submissionId, { editedHeadline: this.f.headline || null, newsSource: this.f.newsSource || null,
        categoryId: this.f.categoryId, countyId: this.f.countyId, cityId: this.f.cityId, adminNotes: this.f.notes || null });
      this.toast.ok('Edits saved.');
      this.selected.set(u);
    } catch (e) { this.error.set(problemMessage(e)); } finally { this.busy.set(false); }
  }

  async setStatus2(status: SubmissionStatus) {
    const s = this.selected();
    if (!s) return;
    this.busy.set(true);
    try {
      const u = await this.api.setSubmissionStatus(s.submissionId, status, this.f.notes || null);
      this.toast.ok(`Marked as ${status.toLowerCase()}.`);
      await this.refresh(u);
    } catch (e) { this.error.set(problemMessage(e)); } finally { this.busy.set(false); }
  }

  async deleteFile(a: SubmissionAttachment) {
    const s = this.selected();
    if (!s || !confirm(`Delete “${a.fileName}”? This cannot be undone.`)) return;
    this.busy.set(true);
    try {
      await this.api.deleteSubmissionFile(s.submissionId, a.id);
      if (this.f.photoId === a.id) this.f.photoId = null;
      const updated = { ...s, attachments: s.attachments.filter(x => x.id !== a.id) };
      this.selected.set(updated);
      this.list.update(l => l && { ...l, items: l.items.map(x => x.submissionId === s.submissionId ? updated : x) });
      this.toast.ok('File deleted.');
    } catch (e) { this.error.set(problemMessage(e)); } finally { this.busy.set(false); }
  }

  async publish() {
    const s = this.selected();
    if (!s) return;
    if (!this.f.headline.trim() || !this.f.newsSource.trim()) { this.error.set('Enter a headline and the news source before publishing.'); return; }
    const articleUrl = s.originalUrl || this.f.articleUrl.trim();
    if (!articleUrl) { this.error.set('Enter the article link before publishing.'); return; }
    this.busy.set(true);
    this.error.set('');
    try {
      const photo = this.f.photoId ? await this.api.useSubmissionPhoto(s.submissionId, this.f.photoId) : null;
      const story = await this.api.publishSubmission(s.submissionId, {
        ...emptyStory(), originalArticleUrl: articleUrl, imageUrl: photo?.url ?? null, imageAltText: photo ? this.f.headline : null, headline: this.f.headline, newsSource: this.f.newsSource,
        shortDescription: this.f.description || null, categoryId: this.f.categoryId, countyId: this.f.countyId, cityId: this.f.cityId,
        headlineType: this.f.headlineType, fontSize: this.f.fontSize as never, publishAction: 'PublishNow',
        submittedBy: s.contributorName, showContributorName: this.f.credit && !!s.contributorName
      });
      this.toast.ok(`Published as story #${story.storyId} and placed on the homepage.`);
      await this.refresh(null);
    } catch (e) {
      this.error.set(problemOf(e)?.duplicate?.message ?? problemMessage(e));
    } finally { this.busy.set(false); }
  }
}

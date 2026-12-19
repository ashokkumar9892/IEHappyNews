import { Component, PLATFORM_ID, PendingTasks, afterNextRender, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { isPlatformBrowser } from '@angular/common';
import { PublicApi, problemMessage, problemOf } from '../core/api.service';
import { FILE_ACCEPT, MAX_FILES, fileSize, prepareFile } from './submission-files';
import { SeoService, SiteService } from '../core/site.service';

/** Public "Submit a Happy News Story" form. Nothing is published automatically — the editor reviews every submission. */
@Component({
  selector: 'np-submit-story-page',
  imports: [FormsModule, RouterLink],
  template: `
    <h2 class="np-page-title">Submit a Happy News Story</h2>
    <p class="np-page-subtitle">Spotted some good news about {{ sites.site()?.geographicArea || 'your community' }}? Send it to the editor!</p>
    <hr class="np-rule-double" />

    @if (result(); as r) {
      <div class="np-form-box" role="status">
        <p class="np-ornament" aria-hidden="true">✦ ✦ ✦</p>
        <p class="np-page-title" style="font-size:1.8rem;margin-top:0">{{ r.accepted ? 'Thank You!' : 'Thanks for Thinking of Us!' }}</p>
        <p class="np-notice" style="text-align:center">{{ r.message }}</p>
        <p style="text-align:center">
          <button class="np-button np-button--outline" type="button" (click)="reset()">Share Another Story</button>
          &nbsp; <a class="np-button" routerLink="/">Back to Today's Edition</a>
        </p>
      </div>
    } @else {
      <form class="np-form-box" (ngSubmit)="submit()" #form="ngForm" novalidate>
        <p class="np-hint" style="margin-top:0">
          We publish headlines that link to news articles about uplifting, heartwarming, inspiring and humorous happenings.
          Please share links to articles that are free to read. Written your own story, or taken a photograph? Attach it below. Our editor reviews every suggestion before it appears in the paper.
        </p>

        <div class="np-field">
          <label class="np-label" for="sub-url">Link to the original news article <span class="np-hint">(not needed if you attach your own story or photograph)</span></label>
          <input id="sub-url" class="np-input" type="url" name="url" [(ngModel)]="model.url" placeholder="https://"
                 autocomplete="url" inputmode="url" [attr.aria-invalid]="!!errors()['url']" aria-describedby="sub-url-err" />
          @if (errors()['url']) { <p class="np-error" id="sub-url-err">{{ errors()['url'] }}</p> }
        </div>

        <div class="np-field">
          <label class="np-label" for="sub-headline">Suggested headline <span class="np-hint">(optional)</span></label>
          <input id="sub-headline" class="np-input" name="suggestedHeadline" maxlength="300" [(ngModel)]="model.suggestedHeadline" />
        </div>

        <div class="np-field">
          <label class="np-label" for="sub-name">Your name <span class="np-hint">(optional — if you would like credit)</span></label>
          <input id="sub-name" class="np-input" name="contributorName" maxlength="100" autocomplete="name" [(ngModel)]="model.contributorName" />
        </div>

        <div class="np-field">
          <label class="np-checkbox">
            <input type="checkbox" name="allowNameDisplay" [(ngModel)]="model.allowNameDisplay" [disabled]="!model.contributorName" />
            <span>Yes, you may print my name with the story (for example, “Submitted by Dorothy M.”).</span>
          </label>
        </div>

        <div class="np-field">
          <label class="np-label" for="sub-comments">Anything else the editor should know? <span class="np-hint">(optional)</span></label>
          <textarea id="sub-comments" class="np-textarea" name="comments" maxlength="2000" [(ngModel)]="model.comments"></textarea>
        </div>

        <div class="np-field">
          <span class="np-label" id="sub-files-label">Photograph or manuscript <span class="np-hint">(optional)</span></span>
          <input #picker id="sub-files" class="np-file__input" type="file" multiple [accept]="accept" aria-labelledby="sub-files-label"
                 aria-describedby="sub-files-hint" [disabled]="busy() || preparing() || files().length >= maxFiles" (change)="addFiles(picker)" />
          <label class="np-button np-button--outline np-file__button" for="sub-files">{{ preparing() ? 'Preparing…' : files().length ? 'Add Another File' : 'Choose a File' }}</label>
          @if (files().length) {
            <ul class="np-file__list">
              @for (f of files(); track f) {
                <li><span>{{ f.name }} <span class="np-hint">({{ size(f.size) }})</span></span>
                  <button type="button" (click)="removeFile(f)" [disabled]="busy()" [attr.aria-label]="'Remove ' + f.name">Remove</button></li>
              }
            </ul>
          }
          <p class="np-hint" id="sub-files-hint" style="margin:.4rem 0 0">
            Up to {{ maxFiles }} files, 8 MB each: photos (JPG, PNG, WEBP), PDF, Word (.docx) or text (.txt).
            Please send only your own work, or work you have permission to share.
          </p>
          @if (errors()['files']) { <p class="np-error" role="alert">{{ errors()['files'] }}</p> }
        </div>

        <!-- Leave this field empty. It is hidden from people and catches automated spam. -->
        <div class="np-honeypot" aria-hidden="true">
          <label for="sub-website">Website</label>
          <input id="sub-website" name="website" tabindex="-1" autocomplete="off" [(ngModel)]="model.website" />
        </div>

        @if (errors()['form']) { <p class="np-error" role="alert">{{ errors()['form'] }}</p> }

        <div style="text-align:center;margin-top:1.4rem">
          <button class="np-button" type="submit" [disabled]="busy() || preparing() || !token()">{{ busy() ? 'Sending…' : 'Send to the Editor' }}</button>
        </div>
        <p class="np-hint" style="text-align:center;margin-top:.8rem">
          No bad news, no politics and no paywalls, please. See our <a routerLink="/privacy">privacy policy</a>.
        </p>
      </form>
    }
  `
})
export class SubmitStoryPage {
  readonly sites = inject(SiteService);
  private api = inject(PublicApi);
  private seo = inject(SeoService);
  private browser = isPlatformBrowser(inject(PLATFORM_ID));

  readonly token = signal<string | null>(null);
  readonly busy = signal(false);
  readonly errors = signal<Record<string, string>>({});
  readonly result = signal<{ accepted: boolean; message: string } | null>(null);
  readonly files = signal<File[]>([]);
  readonly preparing = signal(false);
  readonly accept = FILE_ACCEPT;
  readonly maxFiles = MAX_FILES;
  readonly size = fileSize;
  model = this.empty();

  constructor() {
    inject(PendingTasks).run(async () => {
      await this.sites.load();
      this.seo.set({
        title: 'Submit a Happy News Story',
        description: 'Found a heartwarming, uplifting or funny local news story? Share the link with our editor.',
        path: '/submit-story'
      });
    });
    // The anti-spam form token is issued in the browser, when a person actually sees the form.
    afterNextRender(() => this.refreshToken());
  }

  private empty() {
    return { url: '', suggestedHeadline: '', contributorName: '', comments: '', allowNameDisplay: false, website: '' };
  }

  private async refreshToken() {
    if (!this.browser) return;
    try { this.token.set((await this.api.submissionToken()).token); } catch { this.token.set(null); }
  }

  async addFiles(input: HTMLInputElement) {
    const picked = Array.from(input.files ?? []);
    input.value = ''; // so the same file can be chosen again after it is removed
    if (!picked.length) return;
    this.errors.set({});
    this.preparing.set(true);
    let error = '';
    for (const file of picked) {
      if (this.files().length >= MAX_FILES) { error = `Please attach no more than ${MAX_FILES} files.`; break; }
      try {
        const ready = await prepareFile(file);
        this.files.update(all => [...all, ready]);
      } catch (e) { error = (e as Error).message; }
    }
    this.preparing.set(false);
    if (error) this.errors.set({ files: error });
  }

  removeFile(file: File) {
    this.files.update(all => all.filter(f => f !== file));
    this.errors.set({});
  }

  async submit() {
    const errs: Record<string, string> = {};
    const url = this.model.url.trim();
    if (!url && !this.files().length) errs['url'] = 'Please paste the link to the news article, or attach your own story or photograph.';
    else if (url && !/^https?:\/\/[^\s/$.?#].[^\s]*$/i.test(url) && !/^[^\s]+\.[^\s]+/.test(url)) errs['url'] = 'Please enter a full web address, such as https://example.com/story.';
    this.errors.set(errs);
    if (Object.keys(errs).length) return;

    this.busy.set(true);
    try {
      const r = await this.api.submit({
        url,
        suggestedHeadline: this.model.suggestedHeadline || null,
        contributorName: this.model.contributorName || null,
        comments: this.model.comments || null,
        allowNameDisplay: this.model.allowNameDisplay && !!this.model.contributorName,
        website: this.model.website,
        formToken: this.token() ?? ''
      }, this.files());
      this.result.set(r);
    } catch (e) {
      const p = problemOf(e);
      const field = p?.errors ? Object.keys(p.errors)[0] : null;
      const msg = problemMessage(e);
      this.errors.set(field === 'url' || field === 'files' ? { [field]: msg } : { form: msg });
      if (field === 'formToken') await this.refreshToken();
    } finally {
      this.busy.set(false);
    }
  }

  reset() {
    this.model = this.empty();
    this.files.set([]);
    this.result.set(null);
    this.errors.set({});
    this.refreshToken();
  }
}

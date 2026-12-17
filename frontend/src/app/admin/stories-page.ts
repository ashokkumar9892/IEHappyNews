import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AdminApi, problemMessage } from '../core/api.service';
import { Category, County, Paged, StoryListItem } from '../core/models';
import { ToastService } from './admin-ui';

type StatusTab = 'All' | 'Published' | 'Scheduled' | 'Draft' | 'Archived' | 'Deleted';

@Component({
  selector: 'wr-stories-page',
  imports: [RouterLink, FormsModule, DatePipe],
  template: `
    <div class="mb-4 flex flex-wrap items-end justify-between gap-3">
      <div><h1 class="wr-page-title">News Stories</h1><p class="wr-muted">Add, edit, publish, archive and restore headlines.</p></div>
      <a class="wr-btn wr-btn-primary" routerLink="/wire-room/stories/new">+ Add News Story</a>
    </div>

    <div class="wr-tabs" role="tablist">
      @for (t of tabs; track t) {
        <button type="button" role="tab" class="wr-tab" [class.active]="status() === t" [attr.aria-selected]="status() === t" (click)="setStatus(t)">{{ t }}</button>
      }
    </div>

    <form class="mb-4 grid gap-2 md:grid-cols-5" (ngSubmit)="load(1)">
      <input class="wr-input md:col-span-2" name="q" placeholder="Search headline, source, city or link…" [(ngModel)]="q" aria-label="Search stories" />
      <select class="wr-input" name="cat" [(ngModel)]="categoryId" (ngModelChange)="load(1)" aria-label="Category">
        <option [ngValue]="null">All categories</option>
        @for (c of categories(); track c.categoryId) { <option [ngValue]="c.categoryId">{{ c.name }}</option> }
      </select>
      <select class="wr-input" name="county" [(ngModel)]="countyId" (ngModelChange)="load(1)" aria-label="County">
        <option [ngValue]="null">All counties</option>
        @for (c of counties(); track c.countyId) { <option [ngValue]="c.countyId">{{ c.name }}</option> }
      </select>
      <button class="wr-btn" type="submit">Search</button>
    </form>

    <div class="wr-card overflow-x-auto p-0">
      <table class="wr-table">
        <thead><tr><th>Headline</th><th>Status</th><th>Category</th><th>Published</th><th class="text-right">Clicks</th><th class="text-right">Actions</th></tr></thead>
        <tbody>
          @for (s of result()?.items ?? []; track s.storyId) {
            <tr>
              <td class="max-w-md">
                <a class="font-bold hover:underline" [routerLink]="['/wire-room/stories', s.storyId]" style="font-family:'Playfair Display',Georgia,serif">{{ s.headline }}</a>
                <div class="text-xs text-stone-500">{{ s.newsSource }}@if (s.city) { · {{ s.city }} } · {{ s.headlineType }} / {{ s.fontSize }}</div>
                <div class="mt-1 flex flex-wrap gap-1">
                  @if (s.onHomepage) { <span class="wr-badge wr-badge-home">On homepage</span> }
                  @if (s.isFeatured) { <span class="wr-badge wr-badge-Scheduled">Featured</span> }
                  @if (s.isDemo) { <span class="wr-badge wr-badge-demo">Demo</span> }
                </div>
              </td>
              <td><span class="wr-badge" [class]="'wr-badge wr-badge-' + s.status">{{ s.status }}</span></td>
              <td class="text-xs">{{ s.category || '—' }}<br><span class="text-stone-500">{{ s.county }}</span></td>
              <td class="whitespace-nowrap text-xs">{{ s.publishedDate ? (s.publishedDate | date: 'MMM d, y h:mm a') : '—' }}</td>
              <td class="text-right tabular-nums">{{ s.clicks }}</td>
              <td class="whitespace-nowrap text-right">
                <div class="flex flex-wrap justify-end gap-1">
                  <a class="wr-btn wr-btn-sm" [routerLink]="['/wire-room/stories', s.storyId]">Edit</a>
                  @if (s.status === 'Draft') { <button class="wr-btn wr-btn-sm" type="button" (click)="act(s, 'publish')">Publish</button> }
                  @if (s.status === 'Published' || s.status === 'Scheduled') { <button class="wr-btn wr-btn-sm" type="button" (click)="act(s, 'archive')">Archive</button> }
                  @if (s.status === 'Archived' || s.status === 'Deleted') { <button class="wr-btn wr-btn-sm" type="button" (click)="act(s, 'restore')">Restore</button> }
                  @if (s.status !== 'Deleted') { <button class="wr-btn wr-btn-sm wr-btn-danger" type="button" (click)="remove(s)">Delete</button> }
                  <a class="wr-btn wr-btn-sm" [href]="s.originalArticleUrl" target="_blank" rel="noopener noreferrer" title="Open original article">↗</a>
                </div>
              </td>
            </tr>
          } @empty {
            <tr><td colspan="6" class="py-8 text-center text-stone-500">{{ loading() ? 'Loading…' : 'No stories found.' }}</td></tr>
          }
        </tbody>
      </table>
    </div>
    @if (result(); as r) {
      <div class="mt-3 flex items-center justify-between text-sm">
        <span class="wr-muted">{{ r.total }} stories</span>
        <div class="flex gap-2">
          <button class="wr-btn wr-btn-sm" type="button" [disabled]="r.page <= 1" (click)="load(r.page - 1)">‹ Previous</button>
          <span class="py-1">Page {{ r.page }} of {{ pages(r) }}</span>
          <button class="wr-btn wr-btn-sm" type="button" [disabled]="r.page >= pages(r)" (click)="load(r.page + 1)">Next ›</button>
        </div>
      </div>
    }
  `
})
export class StoriesPage {
  private api = inject(AdminApi);
  private toast = inject(ToastService);
  readonly tabs: StatusTab[] = ['All', 'Published', 'Scheduled', 'Draft', 'Archived', 'Deleted'];
  readonly status = signal<StatusTab>('All');
  readonly result = signal<Paged<StoryListItem> | null>(null);
  readonly loading = signal(false);
  readonly categories = signal<Category[]>([]);
  readonly counties = signal<County[]>([]);
  q = '';
  categoryId: number | null = null;
  countyId: number | null = null;

  constructor() {
    this.api.categories().then(c => this.categories.set(c));
    this.api.counties().then(c => this.counties.set(c));
    this.load(1);
  }

  setStatus(t: StatusTab) { this.status.set(t); this.load(1); }

  async load(page: number) {
    this.loading.set(true);
    try {
      this.result.set(await this.api.stories({ search: this.q, status: this.status(), categoryId: this.categoryId, countyId: this.countyId, page, pageSize: 25 }));
    } catch (e) { this.toast.error(problemMessage(e)); }
    finally { this.loading.set(false); }
  }

  pages(r: Paged<StoryListItem>) { return Math.max(1, Math.ceil(r.total / r.pageSize)); }

  async act(s: StoryListItem, action: 'publish' | 'archive' | 'restore') {
    try {
      await this.api.storyAction(s.storyId, action);
      this.toast.ok(action === 'publish' ? 'Story published.' : action === 'archive' ? 'Story moved to Back Issues.' : 'Story restored.');
      this.load(this.result()?.page ?? 1);
    } catch (e) { this.toast.error(problemMessage(e)); }
  }

  async remove(s: StoryListItem) {
    if (!confirm(`Delete "${s.headline}"?\n\nIt will be removed from the website. You can restore it later from the Deleted tab.`)) return;
    try {
      await this.api.deleteStory(s.storyId);
      this.toast.ok('Story deleted.');
      this.load(this.result()?.page ?? 1);
    } catch (e) { this.toast.error(problemMessage(e)); }
  }
}

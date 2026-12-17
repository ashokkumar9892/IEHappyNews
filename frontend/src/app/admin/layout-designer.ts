import { Component, OnDestroy, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, CdkDropListGroup, moveItemInArray, transferArrayItem } from '@angular/cdk/drag-drop';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { AdminApi, problemMessage } from '../core/api.service';
import {
  AvailableItem, HEADLINE_SIZES, HeadlineSize, LayoutEditor, LayoutItemEditor, LayoutItemType, SECTION_LABELS, SECTION_SPANS, SIZE_LABELS, SectionType
} from '../core/models';
import { ToastService } from './admin-ui';

interface EdItem extends LayoutItemEditor { key: string; }
interface EdSection { key: number; type: SectionType; slots: EdItem[][]; }
interface SlotRef { s: number; c: number; label: string; }

let seq = 0;

/**
 * Visual homepage editor. Editors drag stories and advertisements into the newspaper's sections and columns,
 * change headline sizes and column widths, and publish when ready. Every change is saved to the draft
 * automatically; visitors keep seeing the published layout until "Publish Layout" is pressed.
 */
@Component({
  selector: 'wr-layout-designer',
  imports: [FormsModule, RouterLink, DatePipe, CdkDropListGroup, CdkDropList, CdkDrag, CdkDragHandle],
  template: `
    <div class="mb-3 flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 class="wr-page-title">Homepage Layout</h1>
        <p class="wr-muted">Drag stories and advertisements into place. Changes are saved as a draft — visitors see them only after you publish.</p>
      </div>
      <div class="flex flex-wrap items-center gap-2">
        <span class="text-xs" [class.text-amber-700]="saveState() !== 'saved'" [class.text-green-700]="saveState() === 'saved'" aria-live="polite">
          {{ saveState() === 'saving' ? 'Saving draft…' : saveState() === 'pending' ? 'Unsaved changes…' : saveState() === 'error' ? 'Could not save — retrying on next change' : 'Draft saved' }}
        </span>
        <button class="wr-btn" type="button" (click)="openPreview('desktop')">Preview desktop</button>
        <button class="wr-btn" type="button" (click)="openPreview('mobile')">Preview mobile</button>
        <button class="wr-btn" type="button" (click)="discard()" [disabled]="!meta()?.hasUnpublishedChanges">Discard draft</button>
        <button class="wr-btn wr-btn-red" type="button" (click)="publish()" [disabled]="busy()">Publish Layout</button>
      </div>
    </div>
    @if (meta(); as m) {
      <div class="mb-3 text-xs text-stone-500">
        @if (m.hasUnpublishedChanges) { <span class="wr-badge wr-badge-Scheduled mr-2">Draft differs from the live homepage</span> }
        @else { <span class="wr-badge wr-badge-Published mr-2">Draft matches the live homepage</span> }
        Last published {{ m.publishedDate ? (m.publishedDate | date: 'MMM d, h:mm a') : 'never' }}@if (m.publishedBy) { by {{ m.publishedBy }} }
      </div>
    }

    <div class="grid gap-4 xl:grid-cols-[1fr_320px]" cdkDropListGroup>
      <!-- Newspaper canvas -->
      <div class="min-w-0">
        @for (sec of sections(); track sec.key; let si = $index; let firstSec = $first; let lastSec = $last) {
          <section class="ld-section" [attr.aria-label]="'Section ' + (si + 1)">
            <div class="ld-section-head">
              <strong class="mr-1">Section {{ si + 1 }}@if (si === 0) { · Lead }</strong>
              <label class="sr-only" [attr.for]="'stype' + sec.key">Section layout</label>
              <select class="rounded border border-stone-300 bg-white px-1 py-0.5" [id]="'stype' + sec.key" [ngModel]="sec.type" (ngModelChange)="changeType(si, $event)">
                @for (t of sectionTypes; track t) { <option [value]="t">{{ sectionLabels[t] }}</option> }
              </select>
              <span class="flex-1"></span>
              <button class="wr-btn wr-btn-sm" type="button" (click)="moveSection(si, -1)" [disabled]="firstSec" title="Move section up" aria-label="Move section up">↑</button>
              <button class="wr-btn wr-btn-sm" type="button" (click)="moveSection(si, 1)" [disabled]="lastSec" title="Move section down" aria-label="Move section down">↓</button>
              <button class="wr-btn wr-btn-sm" type="button" (click)="addSection(si + 1, 'ThreeColumns')" title="Insert a section below">+ Section</button>
              <button class="wr-btn wr-btn-sm wr-btn-danger" type="button" (click)="removeSection(si)" title="Remove section" aria-label="Remove section">✕</button>
            </div>
            <div class="ld-slots" [style.grid-template-columns]="columns(sec.type)">
              @for (slot of sec.slots; track $index; let ci = $index) {
                <div class="ld-slot" cdkDropList [cdkDropListData]="slot" (cdkDropListDropped)="drop($event)" [attr.aria-label]="'Section ' + (si + 1) + ', column ' + (ci + 1)">
                  <div class="mb-1 text-[10px] font-bold uppercase tracking-wider text-stone-400">{{ spanLabel(sec.type, ci) }}</div>
                  @for (item of slot; track item.key; let ii = $index) {
                    <div class="ld-item" cdkDrag [cdkDragData]="item" [class.is-ad]="item.itemType === 'Advertisement'" [class.is-hidden]="!item.isVisible">
                      <div class="flex items-start gap-1">
                        <span cdkDragHandle class="cursor-grab select-none text-stone-400" title="Drag to move" aria-hidden="true">⠿</span>
                        <div class="min-w-0 flex-1">
                          <div class="ld-title" [class]="'ld-title ld-title-' + (item.itemType === 'Story' ? (item.fontSize || item.defaultSize) : 'Small')">
                            @if (item.itemType === 'Advertisement') { <span class="text-vintage-brown">AD · </span> }{{ item.title }}
                          </div>
                          @if (item.subtitle) { <div class="truncate text-[11px] text-stone-500">{{ item.subtitle }}</div> }
                          @if (item.warning) { <div class="text-[11px] font-semibold text-amber-700">⚠ {{ item.warning }}</div> }
                        </div>
                      </div>
                      <div class="mt-1.5 flex flex-wrap items-center gap-1">
                        @if (item.itemType === 'Story') {
                          <select class="rounded border border-stone-300 bg-white px-1 py-0.5 text-[11px]" [ngModel]="item.fontSize" (ngModelChange)="setSize(item, $event)" aria-label="Headline size">
                            <option [ngValue]="null">Size: default ({{ sizeLabels[item.defaultSize] }})</option>
                            @for (z of sizes; track z) { <option [ngValue]="z">{{ sizeLabels[z] }}</option> }
                          </select>
                          @if (!(si === 0 && ci === 0 && ii === 0)) {
                            <button class="wr-btn wr-btn-sm !px-1.5 !py-0.5" type="button" (click)="makeLead(item)" title="Make this the lead story">★ Lead</button>
                          }
                        }
                        <span class="flex-1"></span>
                        <button class="wr-btn wr-btn-sm !px-1.5 !py-0.5" type="button" (click)="step(si, ci, ii, -1)" aria-label="Move up" title="Move up">↑</button>
                        <button class="wr-btn wr-btn-sm !px-1.5 !py-0.5" type="button" (click)="step(si, ci, ii, 1)" aria-label="Move down" title="Move down">↓</button>
                        <select class="w-24 rounded border border-stone-300 bg-white px-1 py-0.5 text-[11px]" [ngModel]="''" (ngModelChange)="moveTo(si, ci, ii, $event)" aria-label="Move to column">
                          <option value="">Move to…</option>
                          @for (t of slotRefs(); track t.label) { <option [value]="t.s + ':' + t.c">{{ t.label }}</option> }
                        </select>
                        <button class="wr-btn wr-btn-sm wr-btn-danger !px-1.5 !py-0.5" type="button" (click)="removeItem(si, ci, ii)" aria-label="Remove from homepage" title="Remove from homepage">✕</button>
                      </div>
                    </div>
                  } @empty {
                    <div class="ld-empty">Drop stories or ads here</div>
                  }
                </div>
              }
            </div>
          </section>
        } @empty {
          <div class="wr-card text-center text-stone-500">The page is empty. Add a section to begin.</div>
        }
        <div class="flex flex-wrap gap-2">
          @for (t of sectionTypes; track t) { <button class="wr-btn wr-btn-sm" type="button" (click)="addSection(sections().length, t)">+ {{ sectionLabels[t] }}</button> }
        </div>
      </div>

      <!-- Palette -->
      <aside class="space-y-3 xl:sticky xl:top-4 xl:max-h-[calc(100vh-2rem)] xl:overflow-y-auto">
        <div class="wr-card p-3">
          <label class="wr-label" for="target">Quick add to</label>
          <select id="target" class="wr-input mb-2" [(ngModel)]="target">
            @for (t of slotRefs(); track t.label) { <option [value]="t.s + ':' + t.c">{{ t.label }}</option> }
          </select>
          <input class="wr-input" placeholder="Filter…" [ngModel]="filter()" (ngModelChange)="filter.set($event)" aria-label="Filter unplaced items" />
        </div>
        <div class="wr-card p-3">
          <h2 class="wr-card-title !mb-1">Stories not on the page ({{ paletteStories().length }})</h2>
          <p class="wr-help mb-2">Drag into a column, or press +. Drag an item here to take it off the page.</p>
          <div cdkDropList [cdkDropListData]="paletteStories()" cdkDropListSortingDisabled (cdkDropListDropped)="dropToPalette($event)" class="min-h-[40px]">
            @for (p of paletteStories(); track p.id) {
              <div class="ld-palette-item flex items-start gap-1" cdkDrag [cdkDragData]="p">
                <div class="min-w-0 flex-1"><div class="font-semibold leading-snug">{{ p.title }}</div><div class="truncate text-[11px] text-stone-500">{{ p.subtitle }}@if (!p.isVisible) { · not live yet }</div></div>
                <button class="wr-btn wr-btn-sm !px-1.5 !py-0" type="button" (click)="quickAdd(p)" [attr.aria-label]="'Add ' + p.title">+</button>
              </div>
            } @empty { <p class="wr-muted text-xs">All published stories are on the page.</p> }
          </div>
          <a class="wr-btn-link mt-2 inline-block text-xs" routerLink="/wire-room/stories/new">+ Write a new story</a>
        </div>
        <div class="wr-card p-3">
          <h2 class="wr-card-title !mb-2">Advertisements ({{ paletteAds().length }})</h2>
          <div cdkDropList [cdkDropListData]="paletteAds()" cdkDropListSortingDisabled (cdkDropListDropped)="dropToPalette($event)" class="min-h-[40px]">
            @for (p of paletteAds(); track p.id) {
              <div class="ld-palette-item flex items-start gap-1 border-dashed" cdkDrag [cdkDragData]="p">
                <div class="min-w-0 flex-1"><div class="font-semibold">{{ p.title }}</div><div class="text-[11px] text-stone-500">{{ p.subtitle }} · {{ p.columnSpan }} col</div></div>
                <button class="wr-btn wr-btn-sm !px-1.5 !py-0" type="button" (click)="quickAdd(p)" [attr.aria-label]="'Add ' + p.title">+</button>
              </div>
            } @empty { <p class="wr-muted text-xs">Every advertisement is placed.</p> }
          </div>
        </div>
      </aside>
    </div>

    @if (previewMode(); as mode) {
      <div class="fixed inset-0 z-50 flex flex-col bg-black/70 p-4" role="dialog" aria-modal="true" aria-label="Draft preview">
        <div class="mb-2 flex items-center justify-between text-white">
          <strong>Draft preview — {{ mode === 'mobile' ? 'mobile (390px)' : 'desktop (1280px)' }}</strong>
          <div class="flex gap-2">
            <button class="wr-btn wr-btn-sm" type="button" (click)="openPreview(mode === 'mobile' ? 'desktop' : 'mobile')">Switch to {{ mode === 'mobile' ? 'desktop' : 'mobile' }}</button>
            <button class="wr-btn wr-btn-sm" type="button" (click)="previewMode.set(null)">Close</button>
          </div>
        </div>
        <div class="flex flex-1 justify-center overflow-auto rounded bg-stone-200 p-3">
          <iframe [src]="previewUrl()" title="Homepage draft preview" class="h-full border border-stone-400 bg-white shadow-xl"
                  [style.width.px]="mode === 'mobile' ? 390 : 1280"></iframe>
        </div>
      </div>
    }
  `
})
export class LayoutDesigner implements OnDestroy {
  private api = inject(AdminApi);
  private toast = inject(ToastService);
  private sanitizer = inject(DomSanitizer);

  readonly sizes = HEADLINE_SIZES;
  readonly sizeLabels = SIZE_LABELS;
  readonly sectionTypes: SectionType[] = ['Full', 'WideLeft', 'WideRight', 'ThreeColumns'];
  readonly sectionLabels = SECTION_LABELS;

  readonly sections = signal<EdSection[]>([]);
  readonly meta = signal<LayoutEditor | null>(null);
  readonly available = signal<{ stories: AvailableItem[]; ads: AvailableItem[] }>({ stories: [], ads: [] });
  readonly saveState = signal<'saved' | 'pending' | 'saving' | 'error'>('saved');
  readonly busy = signal(false);
  readonly filter = signal('');
  readonly previewMode = signal<'desktop' | 'mobile' | null>(null);
  readonly previewUrl = signal<SafeResourceUrl | null>(null);
  target = '0:0';
  private timer: ReturnType<typeof setTimeout> | null = null;
  private saving: Promise<void> | null = null;

  private placed = computed(() => {
    const ids = new Set<string>();
    for (const s of this.sections()) for (const slot of s.slots) for (const i of slot) ids.add(i.itemType === 'Story' ? 's' + i.storyId : 'a' + i.advertisementId);
    return ids;
  });
  readonly paletteStories = computed(() => {
    const f = this.filter().toLowerCase();
    return this.available().stories.filter(p => !this.placed().has('s' + p.id) && (!f || p.title.toLowerCase().includes(f) || (p.subtitle ?? '').toLowerCase().includes(f)));
  });
  readonly paletteAds = computed(() => {
    const f = this.filter().toLowerCase();
    return this.available().ads.filter(p => !this.placed().has('a' + p.id) && (!f || p.title.toLowerCase().includes(f)));
  });
  readonly slotRefs = computed<SlotRef[]>(() => this.sections().flatMap((s, si) =>
    s.slots.map((_, ci) => ({ s: si, c: ci, label: `Section ${si + 1} · ${this.spanLabel(s.type, ci)}` }))));

  constructor() { this.load(); }

  ngOnDestroy() {
    if (this.timer) { clearTimeout(this.timer); this.save(); }
  }

  private toEd(i: LayoutItemEditor): EdItem { return { ...i, key: 'k' + (++seq) }; }

  private apply(m: LayoutEditor, replaceSections: boolean) {
    this.meta.set(m);
    // Keep every item the server knows about (placed or not) so dragging back to the palette works.
    const known = new Map<string, AvailableItem>();
    for (const p of m.availableStories) known.set('s' + p.id, p);
    for (const p of m.availableAds) known.set('a' + p.id, p);
    const prev = this.available();
    for (const p of prev.stories) if (!known.has('s' + p.id)) known.set('s' + p.id, p);
    for (const p of prev.ads) if (!known.has('a' + p.id)) known.set('a' + p.id, p);
    for (const s of m.sections) for (const slot of s.slots) for (const i of slot) {
      const k = i.itemType === 'Story' ? 's' + i.storyId : 'a' + i.advertisementId;
      if (!known.has(k)) known.set(k, {
        itemType: i.itemType, id: (i.storyId ?? i.advertisementId)!, title: i.title, subtitle: i.subtitle, headlineType: null,
        defaultSize: i.defaultSize, columnSpan: 1, isVisible: i.isVisible
      });
    }
    const all = [...known.values()];
    this.available.set({ stories: all.filter(x => x.itemType === 'Story'), ads: all.filter(x => x.itemType === 'Advertisement') });
    if (replaceSections) this.sections.set(m.sections.map(s => ({ key: ++seq, type: s.type, slots: s.slots.map(sl => sl.map(i => this.toEd(i))) })));
  }

  async load() {
    try { this.apply(await this.api.layout(), true); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  // ---------- Persistence ----------
  private changed() {
    this.sections.set([...this.sections()]);
    this.saveState.set('pending');
    if (this.timer) clearTimeout(this.timer);
    this.timer = setTimeout(() => { this.timer = null; this.save(); }, 700);
  }

  private save(): Promise<void> {
    const body = this.sections().map(s => ({
      type: s.type,
      slots: s.slots.map(slot => slot.map(i => ({ itemType: i.itemType, storyId: i.storyId, advertisementId: i.advertisementId, fontSize: i.fontSize })))
    }));
    this.saveState.set('saving');
    this.saving = this.api.saveLayout(body)
      .then(m => { this.apply(m, false); if (!this.timer) this.saveState.set('saved'); })
      .catch(e => { this.saveState.set('error'); this.toast.error(problemMessage(e)); });
    return this.saving;
  }

  private async flush() {
    if (this.timer) { clearTimeout(this.timer); this.timer = null; await this.save(); }
    else if (this.saving) await this.saving;
  }

  async publish() {
    if (!confirm('Publish this layout? Visitors will see it immediately.')) return;
    this.busy.set(true);
    try {
      await this.flush();
      this.apply(await this.api.publishLayout(), false);
      this.toast.ok('The homepage has been published.');
    } catch (e) { this.toast.error(problemMessage(e)); }
    finally { this.busy.set(false); }
  }

  async discard() {
    if (!confirm('Discard all draft changes and go back to the live homepage layout?')) return;
    await this.flush();
    try { this.apply(await this.api.discardLayout(), true); this.saveState.set('saved'); this.toast.ok('Draft discarded.'); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  async openPreview(mode: 'desktop' | 'mobile') {
    await this.flush();
    this.previewUrl.set(this.sanitizer.bypassSecurityTrustResourceUrl(`/?preview=draft&t=${Date.now()}`));
    this.previewMode.set(mode);
  }

  // ---------- Editing ----------
  columns(type: SectionType) { return SECTION_SPANS[type].map(s => `minmax(0, ${s}fr)`).join(' '); }
  spanLabel(type: SectionType, ci: number) {
    const span = SECTION_SPANS[type][ci];
    return span === 3 ? 'Full width' : span === 2 ? `Column ${ci + 1} (2 wide)` : `Column ${ci + 1}`;
  }

  private fromAvailable(p: AvailableItem): EdItem {
    return {
      key: 'k' + (++seq), itemType: p.itemType, storyId: p.itemType === 'Story' ? p.id : null, advertisementId: p.itemType === 'Advertisement' ? p.id : null,
      fontSize: null, title: p.title, subtitle: p.subtitle, isVisible: p.isVisible, warning: p.isVisible ? null : 'Not visible on the website yet.',
      defaultSize: p.defaultSize
    };
  }

  drop(event: CdkDragDrop<any, any>) {
    const target = event.container.data as EdItem[];
    if (event.previousContainer === event.container) {
      moveItemInArray(target, event.previousIndex, event.currentIndex);
    } else if (this.isPalette(event.previousContainer.data)) {
      target.splice(event.currentIndex, 0, this.fromAvailable(event.item.data as AvailableItem));
    } else {
      transferArrayItem(event.previousContainer.data as EdItem[], target, event.previousIndex, event.currentIndex);
    }
    this.changed();
  }

  dropToPalette(event: CdkDragDrop<any, any>) {
    if (this.isPalette(event.previousContainer.data)) return;
    (event.previousContainer.data as EdItem[]).splice(event.previousIndex, 1);
    this.changed();
  }

  private isPalette(data: unknown): boolean {
    return data === this.paletteStories() || data === this.paletteAds();
  }

  quickAdd(p: AvailableItem) {
    const [s, c] = this.target.split(':').map(Number);
    const slot = this.sections()[s]?.slots[c];
    if (!slot) { this.toast.error('Add a section first.'); return; }
    slot.unshift(this.fromAvailable(p));
    this.changed();
  }

  setSize(item: EdItem, size: HeadlineSize | null) { item.fontSize = size; this.changed(); }

  removeItem(si: number, ci: number, ii: number) { this.sections()[si].slots[ci].splice(ii, 1); this.changed(); }

  /** Moves an item one place in reading order, crossing into the neighbouring column or section when needed. */
  step(si: number, ci: number, ii: number, dir: -1 | 1) {
    const secs = this.sections();
    const slot = secs[si].slots[ci];
    const [item] = slot.splice(ii, 1);
    const ni = ii + dir;
    if (ni >= 0 && ni <= slot.length) { slot.splice(ni, 0, item); this.changed(); return; }
    const refs = this.slotRefs();
    const idx = refs.findIndex(r => r.s === si && r.c === ci) + dir;
    if (idx < 0 || idx >= refs.length) { slot.splice(ii, 0, item); return; }
    const dest = secs[refs[idx].s].slots[refs[idx].c];
    if (dir < 0) dest.push(item); else dest.unshift(item);
    this.changed();
  }

  moveTo(si: number, ci: number, ii: number, value: string) {
    if (!value) return;
    const [s, c] = value.split(':').map(Number);
    const [item] = this.sections()[si].slots[ci].splice(ii, 1);
    this.sections()[s].slots[c].push(item);
    this.changed();
  }

  async makeLead(item: EdItem) {
    if (item.storyId == null) return;
    await this.flush();
    try {
      this.apply(await this.api.setLead(item.storyId), true);
      this.saveState.set('saved');
      this.toast.ok('Lead story updated in the draft.');
    } catch (e) { this.toast.error(problemMessage(e)); }
  }

  changeType(si: number, type: SectionType) {
    const sec = this.sections()[si];
    const count = SECTION_SPANS[type].length;
    const slots: EdItem[][] = Array.from({ length: count }, () => []);
    sec.slots.forEach((slot, i) => slots[Math.min(i, count - 1)].push(...slot));
    sec.type = type;
    sec.slots = slots;
    this.changed();
  }

  moveSection(si: number, dir: -1 | 1) {
    const secs = this.sections();
    const [s] = secs.splice(si, 1);
    secs.splice(si + dir, 0, s);
    this.changed();
  }

  addSection(at: number, type: SectionType) {
    this.sections().splice(at, 0, { key: ++seq, type, slots: SECTION_SPANS[type].map(() => []) });
    this.changed();
  }

  removeSection(si: number) {
    const count = this.sections()[si].slots.reduce((n, s) => n + s.length, 0);
    if (count && !confirm(`Remove this section? Its ${count} item(s) will be taken off the homepage (they stay available on the right).`)) return;
    this.sections().splice(si, 1);
    this.changed();
  }

  typeOf(i: EdItem): LayoutItemType { return i.itemType; }
}

import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  Advertisement, AdvertisementUpsert, AnalyticsSummary, ApiProblem, AuditEntry, BackIssues, Category, County, CurrentUser, Dashboard,
  DuplicateCheck, Homepage, LayoutEditor, LayoutSectionEditor, MediaFile, Paged, PublicAd, PublicPage, PublicSite, Story, StoryFeed,
  StoryListItem, StoryUpsert, Submission, SubmissionCounts, SubmissionResult, SubmissionStatus, SiteSettings, SiteUser
} from './models';

/** Extracts a friendly message from an API error. */
export function problemMessage(err: unknown, fallback = 'Something went wrong. Please try again.'): string {
  if (err instanceof HttpErrorResponse) {
    const p = err.error as ApiProblem | null;
    if (p?.errors) {
      const first = Object.values(p.errors).flat()[0];
      if (first) return first;
    }
    if (p?.title) return p.title;
    if (err.status === 0) return 'The server could not be reached. Check your connection and try again.';
    if (err.status === 401) return 'Please sign in again.';
    if (err.status === 403) return 'You do not have permission to do that.';
  }
  return fallback;
}

export function problemOf(err: unknown): ApiProblem | null {
  return err instanceof HttpErrorResponse ? (err.error as ApiProblem) : null;
}

/** Public newspaper API. */
@Injectable({ providedIn: 'root' })
export class PublicApi {
  private http = inject(HttpClient);

  site() { return firstValueFrom(this.http.get<PublicSite>('/api/public/site')); }
  homepage(previewDraft = false) {
    const params = previewDraft ? new HttpParams().set('preview', 'draft') : undefined;
    return firstValueFrom(this.http.get<Homepage>('/api/public/homepage', { params }));
  }
  feed(kind: 'category' | 'county' | 'latest', slug: string | null, page = 1) {
    const url = kind === 'latest' ? '/api/public/feed' : `/api/public/feed/${kind}/${encodeURIComponent(slug ?? '')}`;
    return firstValueFrom(this.http.get<StoryFeed>(url, { params: { page } }));
  }
  backIssues(q: { year?: number | null; month?: number | null; county?: string | null; category?: string | null; q?: string | null; page?: number }) {
    let params = new HttpParams();
    for (const [k, v] of Object.entries(q)) if (v !== null && v !== undefined && v !== '') params = params.set(k, String(v));
    return firstValueFrom(this.http.get<BackIssues>('/api/public/back-issues', { params }));
  }
  page(slug: string) { return firstValueFrom(this.http.get<PublicPage>(`/api/public/pages/${slug}`)); }
  submissionToken() { return firstValueFrom(this.http.get<{ token: string }>('/api/public/submissions/token')); }
  submit(body: { url: string; suggestedHeadline: string | null; contributorName: string | null; comments: string | null; allowNameDisplay: boolean; website: string; formToken: string }, files: File[] = []) {
    if (files.length) {
      const fd = new FormData();
      for (const [k, v] of Object.entries(body)) if (v !== null) fd.append(k, String(v));
      for (const f of files) fd.append('files', f, f.name);
      return firstValueFrom(this.http.post<SubmissionResult>('/api/public/submissions/with-files', fd));
    }
    return firstValueFrom(this.http.post<SubmissionResult>('/api/public/submissions', body));
  }
}

/** Wire Room (administration) API. */
@Injectable({ providedIn: 'root' })
export class AdminApi {
  private http = inject(HttpClient);
  private get<T>(url: string, params?: Record<string, string | number | boolean | null | undefined>) {
    let p = new HttpParams();
    for (const [k, v] of Object.entries(params ?? {})) if (v !== null && v !== undefined && v !== '') p = p.set(k, String(v));
    return firstValueFrom(this.http.get<T>(url, { params: p }));
  }
  private post<T>(url: string, body: unknown = {}) { return firstValueFrom(this.http.post<T>(url, body)); }
  private put<T>(url: string, body: unknown) { return firstValueFrom(this.http.put<T>(url, body)); }
  private del(url: string) { return firstValueFrom(this.http.delete<void>(url)); }

  // Auth
  csrf() { return firstValueFrom(this.http.get<void>('/api/auth/csrf')); }
  me() { return firstValueFrom(this.http.get<CurrentUser>('/api/auth/me')); }
  setupStatus() { return this.get<{ setupRequired: boolean; passwordResetAvailable?: boolean }>('/api/auth/setup-status'); }
  forgotPassword(email: string) { return this.post<void>('/api/auth/forgot-password', { email }); }
  resetPassword(body: { email: string; code: string; newPassword: string }) { return this.post<void>('/api/auth/reset-password', body); }
  setup(body: { setupToken: string; email: string; password: string; displayName: string }) { return this.post<CurrentUser>('/api/auth/setup', body); }
  login(body: { email: string; password: string; rememberMe: boolean }) { return this.post<CurrentUser>('/api/auth/login', body); }
  logout() { return this.post<void>('/api/auth/logout'); }
  changePassword(currentPassword: string, newPassword: string) { return this.post<void>('/api/auth/change-password', { currentPassword, newPassword }); }

  // Dashboard
  dashboard() { return this.get<Dashboard>('/api/admin/dashboard'); }
  audit(take = 15) { return this.get<AuditEntry[]>('/api/admin/audit', { take }); }

  // Stories
  stories(q: Record<string, string | number | boolean | null | undefined>) { return this.get<Paged<StoryListItem>>('/api/admin/stories', q); }
  story(id: number) { return this.get<Story>(`/api/admin/stories/${id}`); }
  checkUrl(url: string, excludeStoryId?: number | null) { return this.post<DuplicateCheck>('/api/admin/stories/check-url', { url, excludeStoryId }); }
  createStory(body: StoryUpsert) { return this.post<Story>('/api/admin/stories', body); }
  updateStory(id: number, body: StoryUpsert) { return this.put<Story>(`/api/admin/stories/${id}`, body); }
  storyAction(id: number, action: 'publish' | 'unpublish' | 'archive' | 'restore') { return this.post<Story>(`/api/admin/stories/${id}/${action}`); }
  featureStory(id: number, featured: boolean) { return this.post<Story>(`/api/admin/stories/${id}/feature?featured=${featured}`); }
  deleteStory(id: number) { return this.del(`/api/admin/stories/${id}`); }

  // Advertisements
  ads() { return this.get<Advertisement[]>('/api/admin/advertisements'); }
  ad(id: number) { return this.get<Advertisement>(`/api/admin/advertisements/${id}`); }
  createAd(body: AdvertisementUpsert) { return this.post<Advertisement>('/api/admin/advertisements', body); }
  updateAd(id: number, body: AdvertisementUpsert) { return this.put<Advertisement>(`/api/admin/advertisements/${id}`, body); }
  setAdActive(id: number, active: boolean) { return this.post<Advertisement>(`/api/admin/advertisements/${id}/${active ? 'activate' : 'deactivate'}`); }
  deleteAd(id: number) { return this.del(`/api/admin/advertisements/${id}`); }
  previewAd(id: number) { return this.get<PublicAd>(`/api/admin/advertisements/${id}/preview`); }
  upload(file: File, purpose: string) {
    const fd = new FormData();
    fd.append('file', file);
    fd.append('purpose', purpose);
    return this.post<MediaFile>('/api/admin/media', fd);
  }

  // Submissions
  submissions(status: SubmissionStatus | null, page = 1) { return this.get<Paged<Submission>>('/api/admin/submissions', { status, page }); }
  submissionCounts() { return this.get<SubmissionCounts>('/api/admin/submissions/counts'); }
  updateSubmission(id: number, body: { editedHeadline: string | null; newsSource: string | null; categoryId: number | null; countyId: number | null; cityId: number | null; adminNotes: string | null }) {
    return this.put<Submission>(`/api/admin/submissions/${id}`, body);
  }
  setSubmissionStatus(id: number, status: SubmissionStatus, adminNotes?: string | null) { return this.post<Submission>(`/api/admin/submissions/${id}/status`, { status, adminNotes }); }
  publishSubmission(id: number, body: StoryUpsert) { return this.post<Story>(`/api/admin/submissions/${id}/publish`, body); }
  useSubmissionPhoto(id: number, fileId: number) { return this.post<MediaFile>(`/api/admin/submissions/${id}/attachments/${fileId}/use-as-photo`); }
  deleteSubmissionFile(id: number, fileId: number) { return this.del(`/api/admin/submissions/${id}/attachments/${fileId}`); }

  // Layout
  layout() { return this.get<LayoutEditor>('/api/admin/layout'); }
  saveLayout(sections: { type: string; slots: { itemType: string; storyId: number | null; advertisementId: number | null; fontSize: string | null }[][] }[]) {
    return this.put<LayoutEditor>('/api/admin/layout', { sections });
  }
  publishLayout() { return this.post<LayoutEditor>('/api/admin/layout/publish'); }
  discardLayout() { return this.post<LayoutEditor>('/api/admin/layout/discard'); }
  setLead(storyId: number) { return this.post<LayoutEditor>('/api/admin/layout/lead', { storyId }); }

  // Analytics
  analytics(range: string, from?: string | null, to?: string | null) { return this.get<AnalyticsSummary>('/api/admin/analytics/summary', { range, from, to }); }
  exportUrl(type: string, range: string, from?: string | null, to?: string | null) {
    const p = new URLSearchParams({ type, range });
    if (from) p.set('from', from);
    if (to) p.set('to', to);
    return `/api/admin/analytics/export?${p.toString()}`;
  }

  // Settings
  settings() { return this.get<SiteSettings>('/api/admin/settings'); }
  saveSettings(body: SiteSettings) { return this.put<SiteSettings>('/api/admin/settings', body); }
  settingsOptions() { return this.get<{ mastheadFonts: string[]; bodyFonts: string[]; timeZones: string[] }>('/api/admin/settings/options'); }
  categories() { return this.get<Category[]>('/api/admin/settings/categories'); }
  saveCategory(id: number | null, body: Partial<Category>) {
    return id ? this.put<Category>(`/api/admin/settings/categories/${id}`, body) : this.post<Category>('/api/admin/settings/categories', body);
  }
  deleteCategory(id: number) { return this.del(`/api/admin/settings/categories/${id}`); }
  counties() { return this.get<County[]>('/api/admin/settings/counties'); }
  saveCounty(id: number | null, body: Partial<County>) {
    return id ? this.put<County[]>(`/api/admin/settings/counties/${id}`, body) : this.post<County[]>('/api/admin/settings/counties', body);
  }
  saveCity(id: number | null, body: { countyId: number; name: string; isActive: boolean }) {
    return id ? this.put<County[]>(`/api/admin/settings/cities/${id}`, body) : this.post<County[]>('/api/admin/settings/cities', body);
  }
  removeDemoContent() { return this.post<{ removed: number }>('/api/admin/settings/remove-demo-content'); }

  // Users
  users() { return this.get<SiteUser[]>('/api/admin/users'); }
  createUser(body: { email: string; displayName: string; password: string; role: string }) { return this.post<SiteUser>('/api/admin/users', body); }
  updateUser(id: string, body: { displayName: string; role: string; isActive: boolean }) { return this.put<SiteUser>(`/api/admin/users/${id}`, body); }
  resetUserPassword(id: string, newPassword: string) { return this.post<void>(`/api/admin/users/${id}/reset-password`, { newPassword }); }
  removeUser(id: string) { return this.del(`/api/admin/users/${id}`); }
}

export type { LayoutSectionEditor };

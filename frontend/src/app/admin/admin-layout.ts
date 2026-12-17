import { Component, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { filter } from 'rxjs';
import { AdminApi, problemMessage } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { ToastService } from './admin-ui';

@Component({
  selector: 'wr-admin-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, FormsModule],
  host: { class: 'wire-room block' },
  template: `
    <div class="flex min-h-screen flex-col lg:flex-row">
      <aside class="bg-ink text-paper lg:sticky lg:top-0 lg:h-screen lg:w-60 lg:flex-none lg:overflow-y-auto">
        <div class="flex items-center justify-between px-4 py-4 lg:block">
          <a routerLink="/wire-room" class="block">
            <div class="wr-brand text-3xl leading-none">The Wire Room</div>
            <div class="mt-1 text-[11px] uppercase tracking-widest text-stone-400">{{ auth.user()?.siteName }}</div>
          </a>
          <button class="wr-btn wr-btn-sm lg:hidden" type="button" (click)="menu.set(!menu())" [attr.aria-expanded]="menu()">Menu</button>
        </div>
        <nav class="px-2 pb-4 lg:block" [class.hidden]="!menu()" aria-label="Wire Room">
          @for (l of links; track l.path) {
            @if (!l.admin || auth.isAdmin()) {
              <a [routerLink]="l.path" routerLinkActive="!bg-paper !text-ink" [routerLinkActiveOptions]="{ exact: l.exact }"
                 class="mb-0.5 flex items-center justify-between rounded px-3 py-2 text-sm font-semibold text-stone-200 hover:bg-white/10">
                <span><span class="mr-2 inline-block w-4 text-center" aria-hidden="true">{{ l.icon }}</span>{{ l.label }}</span>
                @if (l.path === '/wire-room/submissions' && pending() > 0) {
                  <span class="rounded-full bg-vintage-red px-2 text-[11px] text-white">{{ pending() }}</span>
                }
              </a>
            }
          }
          <div class="mt-4 border-t border-white/15 px-3 pt-3 text-xs text-stone-400">
            <a href="/" target="_blank" rel="noopener" class="block py-1 hover:text-white">↗ Preview website</a>
            <button type="button" class="block py-1 hover:text-white" (click)="pwOpen.set(true)">Change password</button>
            <button type="button" class="block py-1 hover:text-white" (click)="logout()">Sign out ({{ auth.user()?.displayName }})</button>
          </div>
        </nav>
      </aside>
      <main class="min-w-0 flex-1 p-4 lg:p-8">
        <router-outlet />
      </main>
    </div>

    @if (pwOpen()) {
      <div class="fixed inset-0 z-40 flex items-center justify-center bg-black/40 p-4" role="dialog" aria-modal="true" aria-label="Change password">
        <form class="wr-card w-full max-w-sm space-y-3" (ngSubmit)="changePassword()">
          <h2 class="wr-card-title">Change password</h2>
          <div><label class="wr-label" for="cp1">Current password</label><input id="cp1" class="wr-input" type="password" name="cp1" autocomplete="current-password" [(ngModel)]="pw.current" /></div>
          <div><label class="wr-label" for="cp2">New password</label><input id="cp2" class="wr-input" type="password" name="cp2" autocomplete="new-password" [(ngModel)]="pw.next" /></div>
          <div class="flex justify-end gap-2"><button class="wr-btn" type="button" (click)="pwOpen.set(false)">Cancel</button><button class="wr-btn wr-btn-primary" type="submit">Save</button></div>
        </form>
      </div>
    }
    @if (toast.current(); as t) { <div class="wr-toast" [class.ok]="t.kind === 'ok'" [class.err]="t.kind === 'err'" role="status">{{ t.text }}</div> }
  `
})
export class AdminLayout {
  readonly auth = inject(AuthService);
  readonly toast = inject(ToastService);
  private api = inject(AdminApi);
  private router = inject(Router);
  readonly menu = signal(false);
  readonly pending = signal(0);
  readonly pwOpen = signal(false);
  pw = { current: '', next: '' };

  readonly links = [
    { path: '/wire-room', label: 'Dashboard', icon: '▤', exact: true, admin: false },
    { path: '/wire-room/stories', label: 'News Stories', icon: '✎', exact: false, admin: false },
    { path: '/wire-room/layout', label: 'Homepage Layout', icon: '▦', exact: false, admin: false },
    { path: '/wire-room/submissions', label: 'Submissions', icon: '✉', exact: false, admin: false },
    { path: '/wire-room/advertisements', label: 'Advertisements', icon: '★', exact: false, admin: false },
    { path: '/wire-room/analytics', label: 'Analytics', icon: '↗', exact: false, admin: false },
    { path: '/wire-room/settings', label: 'Website Settings', icon: '⚙', exact: false, admin: true },
    { path: '/wire-room/users', label: 'Users', icon: '☺', exact: false, admin: true }
  ];

  constructor() {
    this.refreshCounts();
    this.router.events.pipe(filter(e => e instanceof NavigationEnd)).subscribe(() => { this.menu.set(false); this.refreshCounts(); });
  }

  private refreshCounts() {
    this.api.submissionCounts().then(c => this.pending.set(c.pending)).catch(() => { });
  }

  async logout() {
    await this.auth.logout();
    this.router.navigateByUrl('/wire-room/login');
  }

  async changePassword() {
    try {
      await this.api.changePassword(this.pw.current, this.pw.next);
      this.pwOpen.set(false);
      this.pw = { current: '', next: '' };
      await this.auth.ensureCsrf();
      this.toast.ok('Password changed.');
    } catch (e) {
      this.toast.error(problemMessage(e));
    }
  }
}

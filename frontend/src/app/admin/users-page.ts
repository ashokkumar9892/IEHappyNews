import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AdminApi, problemMessage } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { SiteUser } from '../core/models';
import { ToastService } from './admin-ui';

@Component({
  selector: 'wr-users-page',
  imports: [FormsModule, DatePipe],
  template: `
    <h1 class="wr-page-title">Users</h1>
    <p class="wr-muted mb-4"><strong>Admins</strong> can change settings and manage users. <strong>Editors</strong> manage stories, ads, submissions and the homepage.</p>

    <div class="wr-card mb-4 overflow-x-auto p-0">
      <table class="wr-table">
        <thead><tr><th>Name</th><th>Email</th><th>Role</th><th>Status</th><th>Last sign-in</th><th class="text-right">Actions</th></tr></thead>
        <tbody>
          @for (u of users(); track u.userId) {
            <tr>
              <td><input class="wr-input" [(ngModel)]="u.displayName" [attr.aria-label]="'Name for ' + u.email" /></td>
              <td class="text-sm">{{ u.email }}@if (u.userId === me()) { <span class="ml-1 text-xs text-stone-500">(you)</span> }</td>
              <td>
                <select class="wr-input" [(ngModel)]="u.role" [disabled]="u.userId === me()" aria-label="Role">
                  <option value="Admin">Admin</option><option value="Editor">Editor</option>
                </select>
              </td>
              <td>
                <label class="flex items-center gap-1 text-sm"><input type="checkbox" [(ngModel)]="u.isActive" [disabled]="u.userId === me()" /> Active</label>
                @if (u.isLockedOut) { <span class="wr-badge wr-badge-Rejected">Locked</span> }
              </td>
              <td class="whitespace-nowrap text-xs">{{ u.lastLoginDate ? (u.lastLoginDate | date: 'MMM d, y h:mm a') : 'Never' }}</td>
              <td class="whitespace-nowrap text-right">
                <button class="wr-btn wr-btn-sm" type="button" (click)="save(u)">Save</button>
                <button class="wr-btn wr-btn-sm" type="button" (click)="resetFor.set(u)">Reset password</button>
                @if (u.userId !== me()) { <button class="wr-btn wr-btn-sm wr-btn-danger" type="button" (click)="remove(u)">Remove</button> }
              </td>
            </tr>
          }
        </tbody>
      </table>
    </div>

    @if (resetFor(); as u) {
      <div class="wr-card mb-4 max-w-lg space-y-2">
        <h2 class="wr-card-title">Set a new password for {{ u.displayName }}</h2>
        <input class="wr-input" type="password" autocomplete="new-password" [(ngModel)]="resetPassword" aria-label="New password" />
        <p class="wr-help">At least 10 characters with upper- and lower-case letters and a number. Share it privately.</p>
        <div class="flex gap-2"><button class="wr-btn wr-btn-primary" type="button" (click)="doReset(u)">Set password</button><button class="wr-btn" type="button" (click)="resetFor.set(null)">Cancel</button></div>
      </div>
    }

    <form class="wr-card max-w-2xl space-y-3" (ngSubmit)="create()">
      <h2 class="wr-card-title">Add a user</h2>
      <div class="grid gap-3 md:grid-cols-2">
        <div><label class="wr-label" for="nu-name">Name</label><input id="nu-name" class="wr-input" name="name" [(ngModel)]="n.displayName" /></div>
        <div><label class="wr-label" for="nu-email">Email</label><input id="nu-email" class="wr-input" type="email" name="email" autocomplete="off" [(ngModel)]="n.email" /></div>
        <div><label class="wr-label" for="nu-pw">Temporary password</label><input id="nu-pw" class="wr-input" type="password" name="pw" autocomplete="new-password" [(ngModel)]="n.password" /></div>
        <div><label class="wr-label" for="nu-role">Role</label><select id="nu-role" class="wr-input" name="role" [(ngModel)]="n.role"><option value="Editor">Editor</option><option value="Admin">Admin</option></select></div>
      </div>
      @if (error()) { <div class="wr-alert wr-alert-err" role="alert">{{ error() }}</div> }
      <button class="wr-btn wr-btn-primary" type="submit">Add user</button>
    </form>
  `
})
export class UsersPage {
  private api = inject(AdminApi);
  private toast = inject(ToastService);
  private auth = inject(AuthService);
  readonly users = signal<SiteUser[]>([]);
  readonly resetFor = signal<SiteUser | null>(null);
  readonly error = signal('');
  readonly me = () => this.auth.user()?.userId;
  resetPassword = '';
  n = { email: '', displayName: '', password: '', role: 'Editor' };

  constructor() { this.load(); }
  async load() { this.users.set(await this.api.users()); }

  async save(u: SiteUser) {
    try { await this.api.updateUser(u.userId, { displayName: u.displayName, role: u.role, isActive: u.isActive }); this.toast.ok('User saved.'); this.load(); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  async doReset(u: SiteUser) {
    try { await this.api.resetUserPassword(u.userId, this.resetPassword); this.toast.ok('Password changed.'); this.resetFor.set(null); this.resetPassword = ''; this.load(); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  async remove(u: SiteUser) {
    if (!confirm(`Remove ${u.displayName} (${u.email}) from this newspaper?`)) return;
    try { await this.api.removeUser(u.userId); this.toast.ok('User removed.'); this.load(); }
    catch (e) { this.toast.error(problemMessage(e)); }
  }

  async create() {
    this.error.set('');
    try {
      await this.api.createUser(this.n);
      this.toast.ok('User added.');
      this.n = { email: '', displayName: '', password: '', role: 'Editor' };
      this.load();
    } catch (e) { this.error.set(problemMessage(e)); }
  }
}

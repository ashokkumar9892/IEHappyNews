import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AdminApi, problemMessage } from '../core/api.service';
import { AuthService } from '../core/auth.service';

/**
 * Secure first-time setup: creates the first administrator of this website.
 * Requires the one-time setup token from the server configuration or log; disabled once an admin exists.
 */
@Component({
  selector: 'wr-setup-page',
  imports: [FormsModule, RouterLink],
  host: { class: 'wire-room flex items-center justify-center p-4' },
  template: `
    <div class="w-full max-w-lg">
      <div class="mb-6 text-center">
        <div class="wr-brand text-5xl text-ink">The Wire Room</div>
        <p class="mt-2 text-sm italic text-stone-600">First-time setup</p>
      </div>
      @if (required() === false) {
        <div class="wr-card space-y-3">
          <p>This website already has an administrator.</p>
          <a class="wr-btn wr-btn-primary" routerLink="/wire-room/login">Go to sign in</a>
        </div>
      } @else {
        <form class="wr-card space-y-4" (ngSubmit)="submit()">
          <p class="text-sm text-stone-600">Create the first administrator account. You will need the <strong>setup token</strong> — it is set by the
            <code>Setup__Token</code> server setting, or printed once in the server log when none is configured.</p>
          <div><label class="wr-label" for="token">Setup token</label><input id="token" class="wr-input font-mono" name="token" autocomplete="off" [(ngModel)]="token" required /></div>
          <div><label class="wr-label" for="name">Your name</label><input id="name" class="wr-input" name="name" autocomplete="name" [(ngModel)]="name" /></div>
          <div><label class="wr-label" for="email">Email</label><input id="email" class="wr-input" type="email" name="email" autocomplete="username" [(ngModel)]="email" required /></div>
          <div>
            <label class="wr-label" for="pw">Password</label>
            <input id="pw" class="wr-input" type="password" name="pw" autocomplete="new-password" [(ngModel)]="password" required />
            <p class="wr-help">At least 10 characters, with upper-case and lower-case letters and a number.</p>
          </div>
          <div><label class="wr-label" for="pw2">Confirm password</label><input id="pw2" class="wr-input" type="password" name="pw2" autocomplete="new-password" [(ngModel)]="password2" required /></div>
          @if (error()) { <div class="wr-alert wr-alert-err" role="alert">{{ error() }}</div> }
          <button class="wr-btn wr-btn-primary w-full py-2.5" type="submit" [disabled]="busy()">{{ busy() ? 'Creating…' : 'Create Administrator' }}</button>
        </form>
      }
    </div>
  `
})
export class SetupPage {
  private auth = inject(AuthService);
  private router = inject(Router);
  readonly required = signal<boolean | null>(null);
  readonly busy = signal(false);
  readonly error = signal('');
  token = ''; name = ''; email = ''; password = ''; password2 = '';

  constructor() {
    inject(AdminApi).setupStatus().then(s => this.required.set(s.setupRequired)).catch(() => this.required.set(null));
  }

  async submit() {
    this.error.set('');
    if (this.password !== this.password2) { this.error.set('The passwords do not match.'); return; }
    this.busy.set(true);
    try {
      await this.auth.setup(this.token.trim(), this.email.trim(), this.password, this.name.trim());
      this.router.navigateByUrl('/wire-room');
    } catch (e) {
      this.error.set(problemMessage(e));
    } finally {
      this.busy.set(false);
    }
  }
}

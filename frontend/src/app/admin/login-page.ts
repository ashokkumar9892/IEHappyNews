import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AdminApi, problemMessage } from '../core/api.service';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'wr-login-page',
  imports: [FormsModule, RouterLink],
  host: { class: 'wire-room flex items-center justify-center p-4' },
  template: `
    <div class="w-full max-w-md">
      <div class="mb-6 text-center">
        <div class="wr-brand text-5xl text-ink">The Wire Room</div>
        <p class="mt-2 text-sm italic text-stone-600">Editors' entrance · Please sign in</p>
      </div>
      <form class="wr-card space-y-4" (ngSubmit)="submit()">
        @if (setupRequired()) {
          <div class="wr-alert wr-alert-warn">This website has no administrator yet. <a class="wr-btn-link" routerLink="/wire-room/setup">Complete first-time setup</a>.</div>
        }
        <div>
          <label class="wr-label" for="email">Email</label>
          <input id="email" class="wr-input" type="email" name="email" autocomplete="username" required [(ngModel)]="email" />
        </div>
        <div>
          <label class="wr-label" for="password">Password</label>
          <input id="password" class="wr-input" type="password" name="password" autocomplete="current-password" required [(ngModel)]="password" />
        </div>
        <label class="flex items-center gap-2 text-sm"><input type="checkbox" name="remember" [(ngModel)]="remember" /> Keep me signed in on this computer</label>
        @if (error()) { <div class="wr-alert wr-alert-err" role="alert">{{ error() }}</div> }
        <button class="wr-btn wr-btn-primary w-full py-2.5" type="submit" [disabled]="busy()">{{ busy() ? 'Signing in…' : 'Sign In' }}</button>
        @if (canReset()) {
          <p class="text-center text-sm"><a class="wr-btn-link" routerLink="/wire-room/forgot-password">Forgot your password?</a></p>
        }
      </form>
      <p class="mt-4 text-center text-sm"><a class="wr-btn-link" href="/">← Back to the newspaper</a></p>
    </div>
  `
})
export class LoginPage {
  private auth = inject(AuthService);
  private router = inject(Router);
  private route = inject(ActivatedRoute);
  email = '';
  password = '';
  remember = false;
  readonly busy = signal(false);
  readonly error = signal('');
  readonly setupRequired = signal(false);
  /** Shown only when the server has email settings, because the reset code is sent by email. */
  readonly canReset = signal(false);

  constructor() {
    inject(AdminApi).setupStatus().then(s => {
      this.setupRequired.set(s.setupRequired);
      this.canReset.set(!s.setupRequired && !!s.passwordResetAvailable);
    }).catch(() => { });
    this.auth.check().then(u => { if (u) this.router.navigateByUrl('/wire-room'); });
  }

  async submit() {
    this.error.set('');
    if (!this.email || !this.password) { this.error.set('Enter your email and password.'); return; }
    this.busy.set(true);
    try {
      await this.auth.login(this.email, this.password, this.remember);
      const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
      this.router.navigateByUrl(returnUrl?.startsWith('/wire-room') ? returnUrl : '/wire-room');
    } catch (e) {
      this.error.set(problemMessage(e, 'Sign in failed.'));
    } finally {
      this.busy.set(false);
    }
  }
}

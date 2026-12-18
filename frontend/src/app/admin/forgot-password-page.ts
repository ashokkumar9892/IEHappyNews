import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AdminApi, problemMessage } from '../core/api.service';
import { AuthService } from '../core/auth.service';

/** Forgot password: ask for a one-time code by email, then type it here with a new password. */
@Component({
  selector: 'wr-forgot-password-page',
  imports: [FormsModule, RouterLink],
  host: { class: 'wire-room flex items-center justify-center p-4' },
  template: `
    <div class="w-full max-w-md">
      <div class="mb-6 text-center">
        <div class="wr-brand text-5xl text-ink">The Wire Room</div>
        <p class="mt-2 text-sm italic text-stone-600">Choose a new password</p>
      </div>
      @switch (step()) {
        @case ('email') {
          <form class="wr-card space-y-4" (ngSubmit)="send()">
            <p class="text-sm text-stone-600">Enter the email address you sign in with. We will send it a one-time code.</p>
            <div><label class="wr-label" for="email">Email</label><input id="email" class="wr-input" type="email" name="email" autocomplete="username" [(ngModel)]="email" /></div>
            @if (error()) { <div class="wr-alert wr-alert-err" role="alert">{{ error() }}</div> }
            <button class="wr-btn wr-btn-primary w-full py-2.5" type="submit" [disabled]="busy()">{{ busy() ? 'Sending…' : 'Email Me a Code' }}</button>
          </form>
        }
        @case ('code') {
          <form class="wr-card space-y-4" (ngSubmit)="reset()">
            <p class="text-sm text-stone-600" role="status">If <strong>{{ email }}</strong> has an account here, a code is on its way. It can take a minute, so check your spam folder too.</p>
            <div><label class="wr-label" for="code">Code from the email</label><input id="code" class="wr-input font-mono" name="code" autocomplete="one-time-code" maxlength="12" placeholder="XXXX-XXXX" [(ngModel)]="code" /></div>
            <div>
              <label class="wr-label" for="pw">New password</label>
              <input id="pw" class="wr-input" type="password" name="pw" autocomplete="new-password" [(ngModel)]="password" />
              <p class="wr-help">At least 10 characters, with upper-case and lower-case letters and a number.</p>
            </div>
            <div><label class="wr-label" for="pw2">Confirm new password</label><input id="pw2" class="wr-input" type="password" name="pw2" autocomplete="new-password" [(ngModel)]="password2" /></div>
            @if (error()) { <div class="wr-alert wr-alert-err" role="alert">{{ error() }}</div> }
            <button class="wr-btn wr-btn-primary w-full py-2.5" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save New Password' }}</button>
            <p class="text-center text-sm"><button type="button" class="wr-btn-link" (click)="again()">Ask for a new code</button></p>
          </form>
        }
        @case ('done') {
          <div class="wr-card space-y-3" role="status">
            <p>Your password has been changed. You can sign in with it now.</p>
            <a class="wr-btn wr-btn-primary" routerLink="/wire-room/login">Go to sign in</a>
          </div>
        }
      }
      @if (step() !== 'done') { <p class="mt-4 text-center text-sm"><a class="wr-btn-link" routerLink="/wire-room/login">← Back to sign in</a></p> }
    </div>
  `
})
export class ForgotPasswordPage {
  private api = inject(AdminApi);
  private auth = inject(AuthService);
  readonly step = signal<'email' | 'code' | 'done'>('email');
  readonly busy = signal(false);
  readonly error = signal('');
  email = ''; code = ''; password = ''; password2 = '';

  async send() {
    this.email = this.email.trim();
    if (!this.email.includes('@')) { this.error.set('Enter your email address.'); return; }
    await this.run(async () => {
      await this.api.forgotPassword(this.email);
      this.step.set('code');
    });
  }

  async reset() {
    if (!this.code.trim()) { this.error.set('Enter the code from the email.'); return; }
    if (this.password !== this.password2) { this.error.set('The passwords do not match.'); return; }
    await this.run(async () => {
      await this.api.resetPassword({ email: this.email, code: this.code, newPassword: this.password });
      this.password = this.password2 = this.code = '';
      this.step.set('done');
    });
  }

  again() {
    this.code = '';
    this.error.set('');
    this.step.set('email');
  }

  private async run(work: () => Promise<void>) {
    this.error.set('');
    this.busy.set(true);
    try {
      await this.auth.ensureCsrf();
      await work();
    } catch (e) {
      this.error.set(problemMessage(e));
    } finally {
      this.busy.set(false);
    }
  }
}

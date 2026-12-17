import { Injectable, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AdminApi } from './api.service';
import { CurrentUser } from './models';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private api = inject(AdminApi);
  readonly user = signal<CurrentUser | null>(null);
  private checked = false;

  async ensureCsrf() {
    try { await this.api.csrf(); } catch { /* the next request will report the problem */ }
  }

  async check(): Promise<CurrentUser | null> {
    if (this.checked) return this.user();
    try {
      this.user.set(await this.api.me());
    } catch {
      this.user.set(null);
    }
    this.checked = true;
    if (this.user()) await this.ensureCsrf();
    return this.user();
  }

  async login(email: string, password: string, rememberMe: boolean) {
    await this.ensureCsrf();
    const user = await this.api.login({ email, password, rememberMe });
    this.user.set(user);
    this.checked = true;
    await this.ensureCsrf(); // tokens are bound to the signed-in identity
    return user;
  }

  async setup(setupToken: string, email: string, password: string, displayName: string) {
    await this.ensureCsrf();
    const user = await this.api.setup({ setupToken, email, password, displayName });
    this.user.set(user);
    this.checked = true;
    await this.ensureCsrf();
    return user;
  }

  async logout() {
    try { await this.api.logout(); } finally {
      this.user.set(null);
      await this.ensureCsrf();
    }
  }

  isAdmin() { return this.user()?.role === 'Admin'; }
}

export const wireRoomGuard: CanActivateFn = async (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = await auth.check();
  return user ? true : router.createUrlTree(['/wire-room/login'], { queryParams: { returnUrl: state.url } });
};

export const siteAdminGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = await auth.check();
  return user?.role === 'Admin' ? true : router.createUrlTree(['/wire-room']);
};

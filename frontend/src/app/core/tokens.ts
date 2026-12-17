import { InjectionToken } from '@angular/core';

/** Backend base URL used for server-side rendering (e.g. http://localhost:5080). Browser calls always use relative URLs. */
export const API_INTERNAL_URL = new InjectionToken<string>('API_INTERNAL_URL', {
  providedIn: 'root',
  factory: () => 'http://localhost:5080'
});

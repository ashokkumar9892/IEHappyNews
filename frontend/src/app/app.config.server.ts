import { mergeApplicationConfig, ApplicationConfig } from '@angular/core';
import { provideServerRendering, withRoutes } from '@angular/ssr';
import { appConfig } from './app.config';
import { serverRoutes } from './app.routes.server';
import { API_INTERNAL_URL } from './core/tokens';

const serverConfig: ApplicationConfig = {
  providers: [
    provideServerRendering(withRoutes(serverRoutes)),
    { provide: API_INTERNAL_URL, useFactory: () => process.env['API_INTERNAL_URL'] || 'http://localhost:5080' }
  ]
};

export const config = mergeApplicationConfig(appConfig, serverConfig);

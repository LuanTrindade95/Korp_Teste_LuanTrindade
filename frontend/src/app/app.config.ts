import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  LOCALE_ID,
  provideBrowserGlobalErrorListeners,
  provideZoneChangeDetection,
} from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localePt from '@angular/common/locales/pt';
import { provideRouter, withComponentInputBinding } from '@angular/router';

import { routes } from './app.routes';
import { carregandoInterceptor } from './core/http/carregando-interceptor';
import { erroInterceptor } from './core/http/erro-interceptor';

registerLocaleData(localePt);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes, withComponentInputBinding()),
    // A ordem importa: o interceptor de carregamento é o mais externo, então ele
    // contabiliza a requisição inteira, inclusive o tempo gasto tratando o erro.
    provideHttpClient(withInterceptors([carregandoInterceptor, erroInterceptor])),
    { provide: LOCALE_ID, useValue: 'pt-BR' },
  ],
};

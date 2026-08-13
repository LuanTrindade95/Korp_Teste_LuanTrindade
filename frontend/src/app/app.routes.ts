import { Routes } from '@angular/router';

/**
 * Todas as telas são carregadas sob demanda (`loadComponent`), então o bundle inicial
 * só contém o que a primeira tela precisa.
 *
 * A rota `notas/nova` precisa vir antes de `notas/:id`, senão "nova" seria
 * interpretado como um identificador.
 */
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'notas' },
  {
    path: 'produtos',
    title: 'Produtos',
    loadComponent: () => import('./features/produtos/produtos-page').then((m) => m.ProdutosPage),
  },
  {
    path: 'notas',
    title: 'Notas fiscais',
    loadComponent: () => import('./features/notas/notas-page').then((m) => m.NotasPage),
  },
  {
    path: 'notas/nova',
    title: 'Nova nota fiscal',
    loadComponent: () => import('./features/notas/nota-form-page').then((m) => m.NotaFormPage),
  },
  {
    path: 'notas/:id/editar',
    title: 'Editar nota fiscal',
    loadComponent: () => import('./features/notas/nota-form-page').then((m) => m.NotaFormPage),
  },
  {
    path: 'notas/:id',
    title: 'Nota fiscal',
    loadComponent: () => import('./features/notas/nota-detalhe-page').then((m) => m.NotaDetalhePage),
  },
  {
    path: 'diagnostico',
    title: 'Diagnóstico',
    loadComponent: () =>
      import('./features/diagnostico/diagnostico-page').then((m) => m.DiagnosticoPage),
  },
  { path: '**', redirectTo: 'notas' },
];

import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    title: 'ITABIS',
    loadComponent: () => import('./home/home').then((m) => m.Home),
  },
  {
    path: 'assets',
    title: 'Assets | ITABIS',
    loadComponent: () => import('./assets/asset-list').then((m) => m.AssetList),
  },
];

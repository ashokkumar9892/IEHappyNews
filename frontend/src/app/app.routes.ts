import { Routes } from '@angular/router';
import { siteAdminGuard, wireRoomGuard } from './core/auth.service';
import { PublicLayout } from './public/public-layout';

export const routes: Routes = [
  {
    path: 'wire-room/login',
    loadComponent: () => import('./admin/login-page').then(m => m.LoginPage),
    title: 'Sign In — The Wire Room'
  },
  {
    path: 'wire-room/setup',
    loadComponent: () => import('./admin/setup-page').then(m => m.SetupPage),
    title: 'First-Time Setup — The Wire Room'
  },
  {
    path: 'wire-room/forgot-password',
    loadComponent: () => import('./admin/forgot-password-page').then(m => m.ForgotPasswordPage),
    title: 'Forgot Password — The Wire Room'
  },
  {
    path: 'wire-room',
    canActivate: [wireRoomGuard],
    loadComponent: () => import('./admin/admin-layout').then(m => m.AdminLayout),
    children: [
      { path: '', loadComponent: () => import('./admin/dashboard-page').then(m => m.DashboardPage), title: 'Dashboard — The Wire Room' },
      { path: 'stories', loadComponent: () => import('./admin/stories-page').then(m => m.StoriesPage), title: 'News Stories — The Wire Room' },
      { path: 'stories/new', loadComponent: () => import('./admin/story-editor').then(m => m.StoryEditor), title: 'Add News Story — The Wire Room' },
      { path: 'stories/:id', loadComponent: () => import('./admin/story-editor').then(m => m.StoryEditor), title: 'Edit Story — The Wire Room' },
      { path: 'layout', loadComponent: () => import('./admin/layout-designer').then(m => m.LayoutDesigner), title: 'Homepage Layout — The Wire Room' },
      { path: 'advertisements', loadComponent: () => import('./admin/ads-page').then(m => m.AdsPage), title: 'Advertisements — The Wire Room' },
      { path: 'advertisements/new', loadComponent: () => import('./admin/ad-editor').then(m => m.AdEditor), title: 'Add Advertisement — The Wire Room' },
      { path: 'advertisements/:id', loadComponent: () => import('./admin/ad-editor').then(m => m.AdEditor), title: 'Edit Advertisement — The Wire Room' },
      { path: 'submissions', loadComponent: () => import('./admin/submissions-page').then(m => m.SubmissionsPage), title: 'Submissions — The Wire Room' },
      { path: 'analytics', loadComponent: () => import('./admin/analytics-page').then(m => m.AnalyticsPage), title: 'Analytics — The Wire Room' },
      { path: 'settings', canActivate: [siteAdminGuard], loadComponent: () => import('./admin/settings-page').then(m => m.SettingsPage), title: 'Website Settings — The Wire Room' },
      { path: 'users', canActivate: [siteAdminGuard], loadComponent: () => import('./admin/users-page').then(m => m.UsersPage), title: 'Users — The Wire Room' }
    ]
  },
  {
    path: '',
    component: PublicLayout,
    children: [
      { path: '', loadComponent: () => import('./public/home-page').then(m => m.HomePage) },
      { path: 'section/:slug', loadComponent: () => import('./public/section-page').then(m => m.SectionPage), data: { kind: 'county' } },
      { path: 'category/:slug', loadComponent: () => import('./public/section-page').then(m => m.SectionPage), data: { kind: 'category' } },
      { path: 'latest', loadComponent: () => import('./public/section-page').then(m => m.SectionPage), data: { kind: 'latest' } },
      { path: 'back-issues', loadComponent: () => import('./public/back-issues-page').then(m => m.BackIssuesPage) },
      { path: 'submit-story', loadComponent: () => import('./public/submit-story-page').then(m => m.SubmitStoryPage) },
      { path: 'about', loadComponent: () => import('./public/info-page').then(m => m.InfoPage), data: { slug: 'about' } },
      { path: 'contact', loadComponent: () => import('./public/info-page').then(m => m.InfoPage), data: { slug: 'contact' } },
      { path: 'privacy', loadComponent: () => import('./public/info-page').then(m => m.InfoPage), data: { slug: 'privacy' } },
      { path: 'terms', loadComponent: () => import('./public/info-page').then(m => m.InfoPage), data: { slug: 'terms' } },
      { path: 'advertise', loadComponent: () => import('./public/info-page').then(m => m.InfoPage), data: { slug: 'advertise' } },
      { path: '**', loadComponent: () => import('./public/info-page').then(m => m.NotFoundPage) }
    ]
  }
];

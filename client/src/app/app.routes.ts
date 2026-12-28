import { Routes } from '@angular/router';
import { RoomDetail } from './pages/room-detail/room-detail';
import { Login } from './pages/login/login';
import { MySessions } from './pages/my-sessions/my-sessions';
import { MySession } from './pages/my-session/my-session';
import { authGuard, roleGuard } from './core/auth/auth-guard';
import { AuthStore } from './core/auth/auth-store';
import { inject } from '@angular/core';

export const routes: Routes = [
    { path: '', pathMatch: 'full', redirectTo: () => (inject(AuthStore).role() === 'Teacher' ? '/sessions' : '/my-sessions') },
    { path: 'groups', loadComponent: () => import('./pages/groups/groups').then((m) => m.Groups), canActivate: [roleGuard('Teacher')] },
    { path: 'groups/:id', loadComponent: () => import('./pages/group-detail/group-detail').then((m) => m.GroupDetail), canActivate: [roleGuard('Teacher')] },
    { path: 'sessions', loadComponent: () => import('./pages/sessions/sessions').then((m) => m.Sessions), canActivate: [roleGuard('Teacher')] },
    { path: 'sessions/new', loadComponent: () => import('./pages/session-new/session-new').then((m) => m.SessionNew), canActivate: [roleGuard('Teacher')] },
    { path: 'sessions/:id', loadComponent: () => import('./pages/session-board/session-board').then((m) => m.SessionBoard), canActivate: [roleGuard('Teacher')] },
    { path: 'sessions/:id/watch/:studentId', data: { bare: true }, loadComponent: () => import('./pages/watch/watch').then((m) => m.Watch), canActivate: [roleGuard('Teacher')] },
    { path: 'my-sessions', component: MySessions, canActivate: [roleGuard('Student')] },
    { path: 'my-sessions/:id', component: MySession, canActivate: [roleGuard('Student')] },
    // bare: only the page, without the bar at the top.
    { path: 'my-sessions/:id/kali', title: 'Kali', data: { bare: true }, loadComponent: () => import('./pages/kali/kali').then((m) => m.Kali), canActivate: [roleGuard('Student')] },
    // The Kali of a teacher who tries a room.
    { path: 'kali', title: 'Kali', data: { bare: true }, loadComponent: () => import('./pages/kali/kali').then((m) => m.Kali), canActivate: [roleGuard('Teacher')] },
    { path: 'my-sessions/:sessionId/rooms/:slug', component: RoomDetail, canActivate: [roleGuard('Student')] },
    { path: 'change-password', data: { bare: true }, loadComponent: () => import('./pages/change-password/change-password').then((m) => m.ChangePassword) },
    { path: 'rooms', loadComponent: () => import('./pages/rooms/rooms').then((m) => m.Rooms), canActivate: [roleGuard('Teacher')] },
    { path: 'rooms/:slug', component: RoomDetail, canActivate: [roleGuard('Teacher')] },
    // The page this was before the store had one of its own.
    { path: 'my-rooms', redirectTo: '/rooms' },
    { path: 'store', loadComponent: () => import('./pages/store/store').then((m) => m.Store), canActivate: [roleGuard('Teacher')] },
    { path: 'store/:slug', loadComponent: () => import('./pages/store-room/store-room').then((m) => m.StoreRoomPage), canActivate: [roleGuard('Teacher')] },
    { path: 'ai', loadComponent: () => import('./pages/ai/ai').then((m) => m.Ai), canActivate: [roleGuard('Teacher')] },
    { path: 'server', loadComponent: () => import('./pages/server/server').then((m) => m.Server), canActivate: [roleGuard('Teacher')] },
    { path: 'guide', loadComponent: () => import('./pages/guide/guide').then((m) => m.Guide), canActivate: [roleGuard('Teacher')] },
    { path: 'guide/:topic', loadComponent: () => import('./pages/guide/guide-topic/guide-topic').then((m) => m.GuideTopic), canActivate: [roleGuard('Teacher')] },
    // The link of an invitation, or the one a new installation shows for its owner.
    { path: 'invite/:token', data: { bare: true }, loadComponent: () => import('./pages/register/register').then((m) => m.Register) },
    { path: 'register', data: { bare: true }, loadComponent: () => import('./pages/register/register').then((m) => m.Register) },
    { path: 'login', data: { bare: true }, component: Login },
    { path: 'labs', loadComponent: () => import('./pages/my-labs/my-labs').then((m) => m.MyLabs), canActivate: [authGuard] },
];

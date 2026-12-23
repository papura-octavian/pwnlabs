import { Routes } from '@angular/router';
import { Rooms } from './pages/rooms/rooms';
import { RoomDetail } from './pages/room-detail/room-detail';
import { Register } from './pages/register/register';
import { Login } from './pages/login/login';
import { MyLabs } from './pages/my-labs/my-labs';
import { Groups } from './pages/groups/groups';
import { GroupDetail } from './pages/group-detail/group-detail';
import { ChangePassword } from './pages/change-password/change-password';
import { authGuard, roleGuard } from './core/auth/auth-guard';
import { AuthStore } from './core/auth/auth-store';
import { inject } from '@angular/core';

export const routes: Routes = [
    { path: '', pathMatch: 'full', redirectTo: () => (inject(AuthStore).role() === 'Teacher' ? '/groups' : '/labs') },
    { path: 'groups', component: Groups, canActivate: [roleGuard('Teacher')] },
    { path: 'groups/:id', component: GroupDetail, canActivate: [roleGuard('Teacher')] },
    { path: 'change-password', component: ChangePassword },
    { path: 'rooms', component: Rooms, canActivate: [authGuard] },
    { path: 'rooms/:slug', component: RoomDetail, canActivate: [authGuard] },
    { path: 'register', component: Register },
    { path: 'login', component: Login },
    { path: 'labs', component: MyLabs, canActivate: [authGuard] },
];

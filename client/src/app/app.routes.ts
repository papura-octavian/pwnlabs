import { Routes } from '@angular/router';
import { Rooms } from './pages/rooms/rooms';
import { RoomDetail } from './pages/room-detail/room-detail';
import { MyRooms } from './pages/my-rooms/my-rooms';
import { Register } from './pages/register/register';
import { Login } from './pages/login/login';
import { MyLabs } from './pages/my-labs/my-labs';
import { Sessions } from './pages/sessions/sessions';
import { SessionNew } from './pages/session-new/session-new';
import { SessionBoard } from './pages/session-board/session-board';
import { MySessions } from './pages/my-sessions/my-sessions';
import { MySession } from './pages/my-session/my-session';
import { Groups } from './pages/groups/groups';
import { GroupDetail } from './pages/group-detail/group-detail';
import { ChangePassword } from './pages/change-password/change-password';
import { authGuard, roleGuard } from './core/auth/auth-guard';
import { AuthStore } from './core/auth/auth-store';
import { inject } from '@angular/core';

export const routes: Routes = [
    { path: '', pathMatch: 'full', redirectTo: () => (inject(AuthStore).role() === 'Teacher' ? '/sessions' : '/my-sessions') },
    { path: 'groups', component: Groups, canActivate: [roleGuard('Teacher')] },
    { path: 'groups/:id', component: GroupDetail, canActivate: [roleGuard('Teacher')] },
    { path: 'sessions', component: Sessions, canActivate: [roleGuard('Teacher')] },
    { path: 'sessions/new', component: SessionNew, canActivate: [roleGuard('Teacher')] },
    { path: 'sessions/:id', component: SessionBoard, canActivate: [roleGuard('Teacher')] },
    { path: 'my-sessions', component: MySessions, canActivate: [roleGuard('Student')] },
    { path: 'my-sessions/:id', component: MySession, canActivate: [roleGuard('Student')] },
    { path: 'my-sessions/:sessionId/rooms/:slug', component: RoomDetail, canActivate: [roleGuard('Student')] },
    { path: 'change-password', component: ChangePassword },
    { path: 'rooms', component: Rooms, canActivate: [roleGuard('Teacher')] },
    { path: 'rooms/:slug', component: RoomDetail, canActivate: [roleGuard('Teacher')] },
    { path: 'my-rooms', component: MyRooms, canActivate: [roleGuard('Teacher')] },
    { path: 'register', component: Register },
    { path: 'login', component: Login },
    { path: 'labs', component: MyLabs, canActivate: [authGuard] },
];

import { Routes } from '@angular/router';
import { Rooms } from './pages/rooms/rooms';
import { RoomDetail } from './pages/room-detail/room-detail';
import { Register } from './pages/register/register';
import { Login } from './pages/login/login';
import { MyLabs } from './pages/my-labs/my-labs';
import { authGuard } from './core/auth/auth-guard';

export const routes: Routes = [
    { path: '', redirectTo: 'rooms', pathMatch: 'full' },
    { path: 'rooms', component: Rooms },
    { path: 'rooms/:slug', component: RoomDetail },
    { path: 'register', component: Register },
    { path: 'login', component: Login },
    { path: 'labs', component: MyLabs, canActivate: [authGuard] },
];

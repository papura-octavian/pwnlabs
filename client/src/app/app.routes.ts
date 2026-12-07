import { Routes } from '@angular/router';
import { Rooms } from './pages/rooms/rooms';

export const routes: Routes = [
    { path: '', redirectTo: 'rooms', pathMatch: 'full' },
    { path: 'rooms', component: Rooms },
];

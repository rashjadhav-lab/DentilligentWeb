import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthLayoutComponent } from '../../shared/auth-layout/auth-layout.component';

@Component({
  selector: 'app-not-found',
  imports: [AuthLayoutComponent, RouterLink],
  template: `
    <app-auth-layout>
      <h1 class="title">Page not found</h1>
      <p class="subtitle">The page you were looking for doesn't exist or has moved.</p>
      <a class="btn btn--primary btn--block" routerLink="/dashboard">Go to your dashboard</a>
    </app-auth-layout>
  `,
})
export class NotFoundComponent {}

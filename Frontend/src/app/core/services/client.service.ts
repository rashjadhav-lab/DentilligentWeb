import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ClientDashboard, ClientProfile } from '../models/api.models';

/** Data for the logged-in client. The server decides whose data it is, from the session cookie. */
@Injectable({ providedIn: 'root' })
export class ClientService {
  private readonly http = inject(HttpClient);

  dashboard(): Observable<ClientDashboard> {
    return this.http.get<ClientDashboard>('/api/client/dashboard');
  }

  profile(): Observable<ClientProfile> {
    return this.http.get<ClientProfile>('/api/client/profile');
  }
}

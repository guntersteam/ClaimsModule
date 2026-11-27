import { HttpClient, HttpContext } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from './api-config';
import { MockLoginResponse, MockUser } from './api.models';
import { SUPPRESS_ERROR_NOTIFICATION } from '../http/error.interceptor';

/** Mock sign-in (decision Q-33): the API issues real, signed, short-lived JWTs for the seeded test users. */
@Injectable({ providedIn: 'root' })
export class AuthApi {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${inject(API_BASE_URL)}/auth`;

  /** The sign-in page reports this failure itself (mock login disabled or API unreachable). */
  mockUsers(): Observable<MockUser[]> {
    return this.http.get<MockUser[]>(`${this.baseUrl}/mock-users`, {
      context: new HttpContext().set(SUPPRESS_ERROR_NOTIFICATION, true),
    });
  }

  login(username: string): Observable<MockLoginResponse> {
    return this.http.post<MockLoginResponse>(`${this.baseUrl}/mock-login`, { username });
  }
}

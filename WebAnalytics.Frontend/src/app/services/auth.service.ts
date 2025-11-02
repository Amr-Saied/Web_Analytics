import { Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { environment } from '../../environments/environment';
import { LoginRequest, RegisterRequest, AuthResponse } from '../models';

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly apiUrl = environment.apiUrl;
  private readonly tokenKey = 'auth_token';
  private readonly emailKey = 'user_email';

  isAuthenticated = signal<boolean>(false);
  userEmail = signal<string | null>(null);

  constructor(private http: HttpClient) {
    this.checkAuthStatus();
  }

  login(credentials: LoginRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/api/auth/login`, credentials).pipe(
      tap(response => {
        this.setToken(response.token);
        this.userEmail.set(credentials.email);
        localStorage.setItem(this.emailKey, credentials.email);
        this.isAuthenticated.set(true);
      })
    );
  }

  register(request: RegisterRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/api/auth/register`, request).pipe(
      tap(response => {
        this.setToken(response.token);
        this.userEmail.set(request.email);
        localStorage.setItem(this.emailKey, request.email);
        this.isAuthenticated.set(true);
      })
    );
  }

  logout(): void {
    localStorage.removeItem(this.tokenKey);
    localStorage.removeItem(this.emailKey);
    this.isAuthenticated.set(false);
    this.userEmail.set(null);
  }

  getToken(): string | null {
    return localStorage.getItem(this.tokenKey);
  }

  private setToken(token: string): void {
    localStorage.setItem(this.tokenKey, token);
  }

  private checkAuthStatus(): void {
    const token = this.getToken();
    const email = localStorage.getItem(this.emailKey);
    
    if (token && email) {
      this.isAuthenticated.set(true);
      this.userEmail.set(email);
    }
  }
}


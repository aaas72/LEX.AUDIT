import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface LawArticle {
  law: string;
  lawNumber: string;
  article: string;
  heading: string;
  text: string[]; // official wording, in Turkish
  url: string;
  rules: string[]; // titles of our rules that rest on the article
}

@Injectable({
  providedIn: 'root'
})
export class LawService {
  private readonly http = inject(HttpClient);

  search(query: string, language: string): Observable<LawArticle[]> {
    return this.http.get<LawArticle[]>(`${environment.apiUrl}/law/search`, {
      params: { q: query },
      headers: { 'Accept-Language': language }
    });
  }
}

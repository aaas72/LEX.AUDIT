import { Component, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { toObservable } from '@angular/core/rxjs-interop';
import { TranslatePipe } from '@ngx-translate/core';
import { Observable, catchError, combineLatest, map, of, startWith, switchMap } from 'rxjs';
import { NavbarComponent } from '../../shared/layouts/navbar/navbar.component';
import { LanguageService } from '../../core/services/language.service';
import { LawArticle, LawService } from '../../core/services/law.service';

interface SearchState {
  query: string;
  loading?: boolean;
  error?: string;
  articles?: LawArticle[];
}

@Component({
  selector: 'app-law',
  standalone: true,
  imports: [CommonModule, TranslatePipe, NavbarComponent],
  templateUrl: './law.component.html'
})
export class LawComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly lawService = inject(LawService);

  // The query lives in the address, so a search can be linked to and the back button works
  readonly state$: Observable<SearchState> = combineLatest([
    this.route.queryParamMap.pipe(map(params => (params.get('q') ?? '').trim())),
    toObservable(inject(LanguageService).currentLang)
  ]).pipe(switchMap(([query, language]) => query ? this.search(query, language) : of({ query })));

  submit(event: Event, query: string) {
    event.preventDefault();
    this.router.navigate([], { queryParams: { q: query.trim() || null } });
  }

  private search(query: string, language: string): Observable<SearchState> {
    return this.lawService.search(query, language).pipe(
      map(articles => ({ query, articles })),
      catchError(response => of({ query, error: response.error?.error ?? 'LAW_PAGE.ERROR' })),
      startWith({ query, loading: true })
    );
  }
}

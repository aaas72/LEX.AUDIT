import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { TranslatePipe, provideTranslateService } from '@ngx-translate/core';
import { CUSTOM_ELEMENTS_SCHEMA, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { of, throwError } from 'rxjs';
import { LanguageService } from '../../core/services/language.service';
import { LawArticle, LawService } from '../../core/services/law.service';
import { LawComponent } from './law.component';

describe('LawComponent', () => {
  const article: LawArticle = {
    law: 'TBK', lawNumber: '6098', article: '344', heading: 'Kira bedeli', text: ['Metin.'], url: 'https://www.mevzuat.gov.tr', rules: []
  };
  const lawService = jasmine.createSpyObj<LawService>('LawService', ['search']);

  function show(query: string | null): HTMLElement {
    const params = of(convertToParamMap(query === null ? {} : { q: query }));
    // The navigation bar has its own services, which do not matter here
    TestBed.overrideComponent(LawComponent, { set: { imports: [CommonModule, TranslatePipe], schemas: [CUSTOM_ELEMENTS_SCHEMA] } });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]), provideTranslateService(),
        { provide: ActivatedRoute, useValue: { queryParamMap: params } },
        { provide: LanguageService, useValue: { currentLang: signal('ar') } },
        { provide: LawService, useValue: lawService }
      ]
    });
    const fixture = TestBed.createComponent(LawComponent);
    fixture.detectChanges();
    fixture.detectChanges(); // the language arrives after the first check
    return fixture.nativeElement;
  }

  beforeEach(() => lawService.search.calls.reset());

  it('searches for the words in the address', () => {
    lawService.search.and.returnValue(of([article]));

    const page = show('TBK 344');

    expect(lawService.search).toHaveBeenCalledOnceWith('TBK 344', 'ar');
    expect(page.querySelector('article')?.textContent).toContain('Metin.');
  });

  it('does not search without words', () => {
    show(null);

    expect(lawService.search).not.toHaveBeenCalled();
  });

  it('shows that a search failed', () => {
    lawService.search.and.returnValue(throwError(() => ({ status: 500 })));

    expect(show('kira').textContent).toContain('LAW_PAGE.ERROR');
  });
});

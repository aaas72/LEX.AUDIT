import { TestBed } from '@angular/core/testing';
import { provideTranslateService } from '@ngx-translate/core';
import { GoverningLaw, PartyRelation, UserRole } from '../../../../core/models/contract.models';
import { UploadRequest } from '../../../../core/services/contract.service';
import { UploadZoneComponent } from './upload-zone.component';

describe('UploadZoneComponent', () => {
  const file = new File(['x'], 'a.pdf', { type: 'application/pdf' });
  let zone: UploadZoneComponent;
  let sent: UploadRequest[];

  const choose = () => zone.onFileSelected({ target: { files: [file] } });

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideTranslateService()] });
    zone = TestBed.createComponent(UploadZoneComponent).componentInstance;
    sent = [];
    zone.uploadRequested.subscribe(request => sent.push(request));
  });

  it('asks for the role, the law and the relation before it sends a file', () => {
    choose();
    expect(zone.errorMessage).toBe('AUDIT.UPLOAD.ERROR_ROLE');
    zone.selectRole(UserRole.Client);
    choose();
    expect(zone.errorMessage).toBe('AUDIT.UPLOAD.ERROR_LAW');
    zone.selectLaw(GoverningLaw.Turkey);
    choose();
    expect(zone.errorMessage).toBe('AUDIT.UPLOAD.ERROR_RELATION');
    zone.selectRelation(PartyRelation.Consumer);
    choose();

    expect(sent).toEqual([{ file, role: UserRole.Client, law: GoverningLaw.Turkey, relation: PartyRelation.Consumer }]);
  });

  for (const [role, law] of [[UserRole.Employee, GoverningLaw.Turkey], [UserRole.Client, GoverningLaw.Other]]) {
    it(`needs no relation for role ${role} under law ${law}`, () => {
      zone.selectRole(role as UserRole);
      zone.selectLaw(law as GoverningLaw);
      choose();

      expect(sent.length).toBe(1);
      expect(sent[0].relation).toBeNull();
    });
  }
});

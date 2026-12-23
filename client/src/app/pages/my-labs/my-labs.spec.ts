import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MyLabs } from './my-labs';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

describe('MyLabs', () => {
  let component: MyLabs;
  let fixture: ComponentFixture<MyLabs>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MyLabs],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(MyLabs);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('shows a panel for each running lab', async () => {
    TestBed.inject(HttpTestingController).expectOne('/api/v1/labs').flush([
      {
        id: 'lab-1',
        url: 'http://127.0.0.1:25321',
        status: 'Running',
        roomSlug: 'sally-shop',
        roomTitle: "Sally's Shop",
        createdAt: '2026-12-18T10:00:00Z',
        expiresAt: '2026-12-18T11:00:00Z',
      },
    ]);
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelectorAll('app-lab-panel').length).toBe(1);
  });

  it('says that no lab runs only after the answer', async () => {
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).not.toContain('You have no running labs');

    TestBed.inject(HttpTestingController).expectOne('/api/v1/labs').flush([]);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('You have no running labs');
  });
});

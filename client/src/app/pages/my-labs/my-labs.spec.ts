import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MyLabs } from './my-labs';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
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
});

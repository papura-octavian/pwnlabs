import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Rooms } from './rooms';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

describe('Rooms', () => {
  let component: Rooms;
  let fixture: ComponentFixture<Rooms>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Rooms],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(Rooms);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});

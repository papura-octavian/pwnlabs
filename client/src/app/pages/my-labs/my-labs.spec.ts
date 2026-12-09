import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MyLabs } from './my-labs';

describe('MyLabs', () => {
  let component: MyLabs;
  let fixture: ComponentFixture<MyLabs>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MyLabs],
    }).compileComponents();

    fixture = TestBed.createComponent(MyLabs);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { makeUser, provideAppTesting, signInAs } from '../../testing/helpers';
import { QuotedPost } from '../models/types';
import { QuotedPostComponent } from './quoted-post';

describe('QuotedPostComponent', () => {
  let fixture: ComponentFixture<QuotedPostComponent>;

  const el = () => fixture.nativeElement as HTMLElement;
  const settle = () => fixture.whenStable();
  const link = () => el().querySelector<HTMLAnchorElement>('a.quoted-post');

  const quoted = (overrides: Partial<QuotedPost> = {}): QuotedPost => ({
    id: 5,
    user: makeUser({ id: 3, username: 'bob', displayName: 'Bob', email: '' }),
    content: 'the original text',
    mediaUrls: [],
    createdAt: '2026-09-20T10:00:00Z',
    ...overrides,
  });

  async function show(quotedPost: QuotedPost | null, link = true) {
    fixture = TestBed.createComponent(QuotedPostComponent);
    fixture.componentRef.setInput('quotedPost', quotedPost);
    fixture.componentRef.setInput('link', link);
    fixture.detectChanges();
    await settle();
  }

  beforeEach(() => {
    localStorage.clear();
    signInAs(makeUser());
    TestBed.configureTestingModule({ imports: [QuotedPostComponent], providers: provideAppTesting() });
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
  });

  it('shows the author and the text', async () => {
    await show(quoted({ content: 'hello there' }));

    expect(el().querySelector('.quoted-display-name')?.textContent).toBe('Bob');
    expect(el().querySelector('.quoted-username')?.textContent).toBe('@bob');
    expect(el().querySelector('.quoted-content')?.textContent).toBe('hello there');
  });

  it("uses the author's avatar, or the default when they have none", async () => {
    await show(quoted({ user: makeUser({ id: 3, username: 'bob', avatarUrl: 'https://img.test/a.png' }) }));
    expect(el().querySelector<HTMLImageElement>('.quoted-avatar')?.src).toBe('https://img.test/a.png');

    await show(quoted({ user: makeUser({ id: 3, username: 'bob', avatarUrl: '' }) }));
    expect(el().querySelector<HTMLImageElement>('.quoted-avatar')?.src).toContain('default_profile_images');
  });

  it('links to the quoted post', async () => {
    await show(quoted({ id: 42 }));

    expect(link()?.getAttribute('href')).toBe('/post/42');
  });

  it('can render as a plain preview without a link', async () => {
    await show(quoted({ id: 42 }), false);

    expect(link()).toBeNull();
    expect(el().querySelector('.quoted-content')?.textContent).toBe('the original text');
  });

  it('does not open the post it is nested inside of when clicked (stops the click there)', async () => {
    await show(quoted({ id: 42 }));
    let reached = false;
    el().addEventListener('click', () => (reached = true));

    link()!.click();
    await settle();

    expect(reached).toBe(false);
  });

  it('shows its own images, resolved against the API, never someone else\'s address', async () => {
    const image = `/uploads/${'a'.repeat(32)}.png`;
    await show(quoted({ mediaUrls: [image, 'https://tracker.example/pixel.png'] }));

    const pictures = [...el().querySelectorAll<HTMLImageElement>('.quoted-media-grid img')];
    expect(pictures).toHaveLength(1);
    expect(pictures[0].getAttribute('src')).toBe(`http://localhost:5168${image}`);
  });

  it('shows no media grid when there are no images', async () => {
    await show(quoted({ mediaUrls: [] }));

    expect(el().querySelector('.quoted-media-grid')).toBeNull();
  });

  it('says the post is unavailable when there is none, without a link', async () => {
    await show(null);

    expect(el().textContent?.trim()).toBe('This post is unavailable');
    expect(link()).toBeNull();
  });
});

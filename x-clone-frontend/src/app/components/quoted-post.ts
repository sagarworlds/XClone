import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { QuotedPost } from '../models/types';
import { mediaSrc } from '../utils/media-url';

/**
 * The post a quote embeds, shown as a small nested card: clicking it opens that post, never the quote around it.
 * When the quoted post was deleted (`quotedPost` is null) it says so instead.
 */
@Component({
  selector: 'app-quoted-post',
  standalone: true,
  imports: [NgTemplateOutlet, RouterLink],
  styles: [`
    .quoted-post {
      display: block;
      margin-bottom: 12px;
      padding: 12px;
      border: 1px solid var(--border-color);
      border-radius: 12px;
      color: var(--text-primary);
    }
    a.quoted-post:hover {
      background-color: rgba(255, 255, 255, 0.02);
      text-decoration: none;
    }
    .quoted-header {
      display: flex;
      align-items: center;
      gap: 6px;
      margin-bottom: 4px;
    }
    .quoted-avatar {
      width: 20px;
      height: 20px;
    }
    .quoted-display-name {
      font-weight: 700;
      font-size: 0.9rem;
    }
    .quoted-username {
      color: var(--text-secondary);
      font-size: 0.85rem;
    }
    .quoted-content {
      font-size: 0.9rem;
      line-height: 1.35;
      white-space: pre-wrap;
      word-break: break-word;
    }
    .quoted-media-grid {
      display: grid;
      grid-template-columns: repeat(2, 1fr);
      gap: 2px;
      margin-top: 8px;
      border-radius: 8px;
      overflow: hidden;
    }
    .quoted-media-grid.count-1 {
      grid-template-columns: 1fr;
    }
    .quoted-media-grid img {
      display: block;
      width: 100%;
      max-height: 240px;
      object-fit: cover;
    }
    .quoted-unavailable {
      color: var(--text-secondary);
      font-style: italic;
      font-size: 0.9rem;
    }
  `],
  template: `
    @if (quotedPost(); as q) {
      <ng-template #body>
        <div class="quoted-header">
          <img [src]="q.user.avatarUrl || defaultAvatar" alt="Avatar" class="avatar quoted-avatar" />
          <span class="quoted-display-name">{{ q.user.displayName }}</span>
          <span class="quoted-username">@{{ q.user.username }}</span>
        </div>
        <p class="quoted-content">{{ q.content }}</p>
        @if (images().length > 0) {
          <div class="quoted-media-grid" [class]="'quoted-media-grid count-' + images().length">
            @for (image of images(); track image) {
              <img [src]="image" alt="Attached image" loading="lazy" />
            }
          </div>
        }
      </ng-template>
      @if (link()) {
        <a class="quoted-post" [routerLink]="['/post', q.id]" (click)="$event.stopPropagation()">
          <ng-container *ngTemplateOutlet="body" />
        </a>
      } @else {
        <div class="quoted-post">
          <ng-container *ngTemplateOutlet="body" />
        </div>
      }
    } @else {
      <div class="quoted-post quoted-unavailable">This post is unavailable</div>
    }
  `,
})
export class QuotedPostComponent {
  /** The embedded post, or null when it was deleted (or never set). */
  readonly quotedPost = input.required<QuotedPost | null>();
  /** Set to false when shown as a preview inside the quote modal so clicking it does not navigate away. */
  readonly link = input(true);

  readonly defaultAvatar = 'https://abs.twimg.com/sticky/default_profile_images/default_profile_normal.png';
  readonly images = computed(() =>
    (this.quotedPost()?.mediaUrls ?? []).map(mediaSrc).filter((src): src is string => src !== null),
  );
}

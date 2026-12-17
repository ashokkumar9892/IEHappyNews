import { Component, computed, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HeadlineSize, PublicStory } from '../core/models';

/**
 * Renders one news item in newspaper style. The headline opens the original article (via the tracked
 * redirect) in a new tab. Size controls typography; "lead" adds the photograph beside the text.
 */
@Component({
  selector: 'np-story',
  imports: [DatePipe],
  host: { '[class]': 'hostClass()' },
  template: `
    @let s = story();
    @if (showPhoto() && s.imageUrl) {
      <figure class="np-photo">
        <img [src]="s.imageUrl" [alt]="s.imageAlt || s.headline" [attr.loading]="eager() ? 'eager' : 'lazy'"
             [attr.fetchpriority]="eager() ? 'high' : null" decoding="async" width="800" height="500" />
        @if (s.isDemo) { <figcaption>Illustration — demonstration image</figcaption> }
      </figure>
    }
    <div>
      @if (showKicker() && s.category) { <span class="story__kicker">{{ s.category }}</span> }
      <h3 class="story__headline">
        <a [href]="s.link" target="_blank" rel="noopener" [attr.aria-label]="s.headline + ' (opens the original article in a new tab)'">{{ s.headline }}</a>
      </h3>
      @if (showDeck() && s.description) {
        <p class="story__deck">
          @if (s.city) { <span class="story__dateline">{{ s.city }} — </span> }{{ s.description }}
        </p>
      }
      <div class="story__meta">
        <span>{{ s.source }}</span>
        @if (!showDeck() || !s.description) { @if (s.city) { <span class="sep">·</span><span>{{ s.city }}</span> } }
        @if (s.publishedDate && showDate()) { <span class="sep">·</span><time [attr.datetime]="s.publishedDate">{{ s.publishedDate | date: 'MMM d, y' : timeZone() }}</time> }
        <span class="sep">·</span><a [href]="s.link" target="_blank" rel="noopener" tabindex="-1">Read the original story ↗</a>
        @if (s.isDemo) { <span class="story__sample" title="Fictional story for demonstration only">Sample</span> }
      </div>
      @if (s.submittedBy) { <div class="story__credit">Submitted by {{ s.submittedBy }}</div> }
    </div>
  `
})
export class StoryView {
  readonly story = input.required<PublicStory>();
  readonly size = input<HeadlineSize | null>(null);
  readonly span = input(1);
  readonly lead = input(false);
  readonly compact = input(false);
  readonly eager = input(false);
  readonly timeZone = input<string | undefined>('America/Los_Angeles');

  readonly effectiveSize = computed(() => this.size() ?? this.story().size);
  readonly showPhoto = computed(() => !this.compact() && (this.effectiveSize() === 'ExtraLarge' || this.effectiveSize() === 'Large' || this.span() >= 2));
  readonly showDeck = computed(() => !this.compact() && this.effectiveSize() !== 'Small');
  readonly showKicker = computed(() => !this.compact());
  readonly showDate = computed(() => true);

  readonly hostClass = computed(() => {
    const classes = ['story', `story--${this.effectiveSize()}`];
    if (this.span() >= 2) classes.push('story--wide');
    if (this.lead() && this.story().imageUrl) classes.push('story--lead-photo');
    if (this.compact()) classes.push('np-brief');
    return classes.join(' ');
  });
}

// Types mirroring the backend DTOs (IEHappyNews.Core.Dtos). Enums are serialized as strings.

export type HeadlineType = 'Lead' | 'Featured' | 'Standard';
export type HeadlineSize = 'Small' | 'Medium' | 'Large' | 'ExtraLarge';
export type SectionType = 'Full' | 'WideLeft' | 'WideRight' | 'ThreeColumns';
export type LayoutItemType = 'Story' | 'Advertisement';
export type AdTemplate = 'Image' | 'Radio' | 'Bargain' | 'Savings' | 'Classic' | 'Coupon' | 'Announcement';
export type SubmissionStatus = 'Pending' | 'Approved' | 'Rejected' | 'Spam' | 'Published';
export type PublishAction = 'Draft' | 'PublishNow' | 'Schedule';

export const HEADLINE_SIZES: HeadlineSize[] = ['Small', 'Medium', 'Large', 'ExtraLarge'];
export const SIZE_LABELS: Record<HeadlineSize, string> = { Small: 'Small', Medium: 'Medium', Large: 'Large', ExtraLarge: 'Extra Large' };
export const SECTION_SPANS: Record<SectionType, number[]> = {
  Full: [3], WideLeft: [2, 1], WideRight: [1, 2], ThreeColumns: [1, 1, 1]
};
export const SECTION_LABELS: Record<SectionType, string> = {
  Full: 'Full width (3 columns)', WideLeft: 'Wide + narrow (2 + 1)', WideRight: 'Narrow + wide (1 + 2)', ThreeColumns: 'Three columns (1 + 1 + 1)'
};
export const AD_TEMPLATES: { value: AdTemplate; label: string }[] = [
  { value: 'Radio', label: 'Vintage Radio' },
  { value: 'Bargain', label: 'Bargain Starburst' },
  { value: 'Savings', label: 'Bold Savings' },
  { value: 'Classic', label: 'Classic Ornamental' },
  { value: 'Coupon', label: 'Clip-Out Coupon' },
  { value: 'Announcement', label: 'Full-Width Announcement' },
  { value: 'Image', label: 'Uploaded Image' }
];

export interface LinkDto { label: string; url: string; description?: string | null; }
export interface NavItem { name: string; slug: string; }

export interface PublicSite {
  websiteName: string; mastheadText: string; tagline: string; subtitle: string; geographicArea: string; state: string;
  topBarRightText: string; editionDate: string; editionDateIso: string; volumeLabel: string;
  primaryColor: string; secondaryColor: string; backgroundColor: string; mastheadFont: string; bodyFont: string;
  logoPath: string | null; contactEmail: string; footerContent: string;
  socialLinks: LinkDto[]; promoLinks: LinkDto[]; navCategories: NavItem[]; categories: NavItem[]; counties: NavItem[];
  seo: { title: string; description: string; keywords: string; ogImage: string | null };
  canonicalBaseUrl: string; hasDemoContent: boolean;
}

export interface PublicStory {
  id: number; headline: string; link: string; source: string; description: string | null; imageUrl: string | null; imageAlt: string | null;
  category: string | null; categorySlug: string | null; county: string | null; city: string | null;
  publishedDate: string | null; articleDate: string | null; submittedBy: string | null;
  headlineType: HeadlineType; size: HeadlineSize; isDemo: boolean;
}

export interface PublicAd {
  id: number; template: AdTemplate; advertiser: string; headline: string | null; subheadline: string | null; body: string | null;
  callToAction: string | null; displayUrl: string | null; imageUrl: string | null; altText: string | null; link: string; columnSpan: number;
}

export interface HomepageItem { kind: LayoutItemType; size: HeadlineSize; story: PublicStory | null; ad: PublicAd | null; }
export interface HomepageSlot { span: number; items: HomepageItem[]; }
export interface HomepageSection { type: SectionType; slots: HomepageSlot[]; }
export interface Homepage { sections: HomepageSection[]; briefs: PublicStory[]; isPreview: boolean; }

export interface FeedItem { kind: LayoutItemType; story: PublicStory | null; ad: PublicAd | null; }
export interface StoryFeed { title: string; subtitle: string | null; items: FeedItem[]; page: number; pageSize: number; totalStories: number; }

export interface BackIssueGroup { date: string; label: string; stories: PublicStory[]; }
export interface BackIssues { groups: BackIssueGroup[]; page: number; pageSize: number; totalStories: number; years: number[]; }

export interface PublicPage { slug: string; title: string; paragraphs: string[]; }
export interface SubmissionResult { accepted: boolean; message: string; }

// ---------- Admin ----------
export interface CurrentUser { userId: string; email: string; displayName: string; role: 'Admin' | 'Editor'; siteName: string; siteId: number; }
export interface Paged<T> { items: T[]; page: number; pageSize: number; total: number; }

export interface StoryListItem {
  storyId: number; headline: string; newsSource: string; originalArticleUrl: string; category: string | null; county: string | null; city: string | null;
  headlineType: HeadlineType; fontSize: HeadlineSize; isFeatured: boolean; isPublished: boolean; isArchived: boolean; isDeleted: boolean; isDemo: boolean;
  status: 'Published' | 'Draft' | 'Scheduled' | 'Archived' | 'Deleted'; publishedDate: string | null; modifiedDate: string; onHomepage: boolean; clicks: number;
}

export interface Story {
  storyId: number; headline: string; originalArticleUrl: string; normalizedUrl: string; newsSource: string; shortDescription: string | null;
  imageUrl: string | null; imageAltText: string | null; categoryId: number | null; countyId: number | null; cityId: number | null;
  headlineType: HeadlineType; columnSpan: number; fontSize: HeadlineSize; displayOrder: number; isFeatured: boolean; isPublished: boolean;
  isArchived: boolean; isDeleted: boolean; isDemo: boolean; status: string; publishedDate: string | null; articleDate: string | null;
  submittedBy: string | null; showContributorName: boolean; submissionId: number | null; createdDate: string; modifiedDate: string;
  createdBy: string | null; modifiedBy: string | null;
}

export interface StoryUpsert {
  headline: string; originalArticleUrl: string; newsSource: string; shortDescription: string | null; imageUrl: string | null; imageAltText: string | null;
  categoryId: number | null; countyId: number | null; cityId: number | null; headlineType: HeadlineType; fontSize: HeadlineSize; isFeatured: boolean;
  publishAction: PublishAction; scheduledDate: string | null; articleDate: string | null; submittedBy: string | null; showContributorName: boolean;
  addToHomepage: boolean; confirmDuplicate: boolean;
}

export interface DuplicateMatch { kind: string; id: number | null; headline: string | null; status: string; date: string | null; }
export interface DuplicateCheck { isDuplicate: boolean; isBlocking: boolean; message: string | null; normalizedUrl: string; matches: DuplicateMatch[]; }

export interface Advertisement {
  advertisementId: number; advertisementName: string; advertiserName: string; template: AdTemplate; imagePath: string | null; alternativeText: string | null;
  headline: string | null; subheadline: string | null; bodyText: string | null; callToAction: string | null; displayUrl: string | null;
  destinationUrl: string; startDate: string | null; endDate: string | null; displayOrder: number; columnSpan: number; isActive: boolean;
  isCurrentlyRunning: boolean; status: string; onHomepage: boolean; impressions: number; clicks: number; clickThroughRate: number;
  createdDate: string; modifiedDate: string;
}
export type AdvertisementUpsert = Omit<Advertisement, 'advertisementId' | 'isCurrentlyRunning' | 'status' | 'onHomepage' | 'impressions' | 'clicks' | 'clickThroughRate' | 'createdDate' | 'modifiedDate'> & { addToHomepage: boolean };

export interface MediaFile { mediaFileId: number; url: string; originalFileName: string; contentType: string; sizeBytes: number; width: number; height: number; createdDate: string; }

export interface Submission {
  submissionId: number; originalUrl: string; sourceHost: string; suggestedHeadline: string | null; contributorName: string | null; allowNameDisplay: boolean;
  comments: string | null; status: SubmissionStatus; adminNotes: string | null; editedHeadline: string | null; newsSource: string | null;
  categoryId: number | null; countyId: number | null; cityId: number | null; reviewedBy: string | null; reviewedDate: string | null;
  storyId: number | null; createdDate: string; duplicate: DuplicateCheck; attachments: SubmissionAttachment[];
}
export interface SubmissionAttachment { id: number; fileName: string; isImage: boolean; sizeBytes: number; width: number; height: number; url: string; }
export interface SubmissionCounts { pending: number; approved: number; rejected: number; spam: number; published: number; }

export interface LayoutItemEditor {
  itemType: LayoutItemType; storyId: number | null; advertisementId: number | null; fontSize: HeadlineSize | null;
  title: string; subtitle: string | null; isVisible: boolean; warning: string | null; defaultSize: HeadlineSize;
}
export interface LayoutSectionEditor { type: SectionType; slots: LayoutItemEditor[][]; }
export interface AvailableItem {
  itemType: LayoutItemType; id: number; title: string; subtitle: string | null; headlineType: HeadlineType | null;
  defaultSize: HeadlineSize; columnSpan: number; isVisible: boolean;
}
export interface LayoutEditor {
  sections: LayoutSectionEditor[]; availableStories: AvailableItem[]; availableAds: AvailableItem[]; hasUnpublishedChanges: boolean;
  draftModifiedDate: string | null; draftModifiedBy: string | null; publishedDate: string | null; publishedBy: string | null;
}

export interface TopItem { id: number; title: string; subtitle: string | null; clicks: number; validClicks: number; impressions: number; clickThroughRate: number; }
export interface DailyPoint { date: string; pageViews: number; visitors: number; storyClicks: number; adClicks: number; adImpressions: number; }

export interface Dashboard {
  totalPublishedStories: number; todayPublishedStories: number; pendingSubmissions: number; archivedStories: number; activeAdvertisements: number;
  scheduledStories: number; draftStories: number; todayVisitors: number; todayPageViews: number; todayStoryClicks: number; todayAdClicks: number;
  last7DaysClicks: number; last30DaysClicks: number; popularStories: TopItem[]; popularAds: TopItem[]; last14Days: DailyPoint[];
  layoutHasUnpublishedChanges: boolean; hasDemoContent: boolean;
}

export interface AnalyticsSummary {
  from: string; to: string; pageViews: number; estimatedVisitors: number; storyClicksRaw: number; storyClicksValid: number;
  adImpressions: number; adClicksRaw: number; adClicksValid: number; adClickThroughRate: number; daily: DailyPoint[];
  topStories: TopItem[]; topAds: TopItem[]; topAdvertisers: TopItem[]; topPages: TopItem[];
}

export interface SiteSettings {
  siteId: number; websiteName: string; domainName: string; mastheadText: string; logoPath: string | null; tagline: string; subtitle: string;
  geographicArea: string; state: string; timeZone: string; topBarRightText: string; launchDate: string; primaryColor: string; secondaryColor: string;
  backgroundColor: string; mastheadFont: string; bodyFont: string; contactEmail: string; aboutUsContent: string; privacyPolicy: string;
  termsAndConditions: string; advertiseContent: string; footerContent: string; socialMediaLinks: LinkDto[]; promoLinks: LinkDto[];
  adFrequency: number; autoArchiveEnabled: boolean; autoArchiveDays: number; seoTitle: string; seoDescription: string; seoKeywords: string;
  ogImagePath: string | null; domains: string[];
}
export interface Category { categoryId: number; name: string; slug: string; displayOrder: number; showInNavigation: boolean; isActive: boolean; storyCount: number; }
export interface City { cityId: number; countyId: number; name: string; isActive: boolean; }
export interface County { countyId: number; name: string; slug: string; displayOrder: number; isActive: boolean; cities: City[]; }
export interface SiteUser { userId: string; email: string; displayName: string; role: string; isActive: boolean; isLockedOut: boolean; lastLoginDate: string | null; createdDate: string; }
export interface AuditEntry { auditLogId: number; userName: string | null; action: string; entityType: string; entityId: string | null; details: string | null; createdDate: string; }

export interface ApiProblem { status?: number; title?: string; type?: string; errors?: Record<string, string[]>; duplicate?: DuplicateCheck; }

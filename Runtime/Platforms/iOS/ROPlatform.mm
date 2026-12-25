#import <SafariServices/SafariServices.h>
#import <StoreKit/StoreKit.h>
#import <UIKit/UIKit.h>
#import <UserNotifications/UserNotifications.h>
#include <mach/mach_time.h>

// Every function runs on the main thread, which is Unity's thread too.
// value: for an alert, the chosen action, or -1 while there is no screen to show it on. error: why nothing opened, null when the player is back.
typedef void (*ROPlatformDone)(int request, int value, const char *error);
typedef void (*ROPlatformVisibility)(bool away, int64_t milliseconds);

static void ROPlatformLater(dispatch_block_t action) {
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 50 * NSEC_PER_MSEC), dispatch_get_main_queue(), action);
}

static UIViewController *ROPlatformPresenter() {
    UIViewController *top = nil;
    for (UIScene *scene in UIApplication.sharedApplication.connectedScenes) {
        if (scene.activationState != UISceneActivationStateForegroundActive && scene.activationState != UISceneActivationStateForegroundInactive) continue;
        if (![scene isKindOfClass:UIWindowScene.class]) continue;
        for (UIWindow *window in ((UIWindowScene *)scene).windows) if (window.isKeyWindow && window.rootViewController) top = window.rootViewController;
    }
    while (top.presentedViewController && !top.presentedViewController.isBeingDismissed) top = top.presentedViewController;
    return top;
}

// UIKit drops a presentation that starts while another screen is still opening or closing, such as an SDK form, so wait for it.
static bool ROPlatformBusy(UIViewController *presenter) {
    return presenter.presentedViewController || presenter.isBeingPresented;
}

#pragma mark - Alert

static NSMutableDictionary<NSNumber *, UIAlertController *> *ROPlatformAlerts() {
    static NSMutableDictionary *alerts = [NSMutableDictionary new];
    return alerts;
}

static void ROPlatformWatchAlert(UIAlertController *alert, int request, int missing, ROPlatformDone done);

static void ROPlatformPresentAlert(UIAlertController *alert, int request, ROPlatformDone done) {
    if (ROPlatformAlerts()[@(request)] != alert) return;
    UIViewController *presenter = ROPlatformPresenter();
    if (!presenter) {
        [ROPlatformAlerts() removeObjectForKey:@(request)];
        done(request, -1, nullptr);
        return;
    }
    if (ROPlatformBusy(presenter)) {
        ROPlatformLater(^{ ROPlatformPresentAlert(alert, request, done); });
        return;
    }
    [presenter presentViewController:alert animated:YES completion:^{ ROPlatformWatchAlert(alert, request, 0, done); }];
}

// A screen that closes takes the alerts above it with it. The player has not answered yet, so show the alert again.
static void ROPlatformWatchAlert(UIAlertController *alert, int request, int missing, ROPlatformDone done) {
    if (ROPlatformAlerts()[@(request)] != alert) return;
    missing = alert.presentingViewController ? 0 : missing + 1;
    if (missing > 4) ROPlatformPresentAlert(alert, request, done);
    else ROPlatformLater(^{ ROPlatformWatchAlert(alert, request, missing, done); });
}

static void ROPlatformCloseAlert(UIAlertController *alert) {
    // Closing a covered alert would close the ones on top of it too, without a result.
    if (alert.isBeingPresented || alert.presentedViewController) {
        ROPlatformLater(^{ ROPlatformCloseAlert(alert); });
        return;
    }
    [alert.presentingViewController dismissViewControllerAnimated:YES completion:nil];
}

extern "C" void ROPlatformShowAlert(int request, const char *title, const char *message, const char **labels, const int *styles, const int *enabled, int count, ROPlatformDone done) {
    UIAlertController *alert = [UIAlertController alertControllerWithTitle:@(title) message:@(message) preferredStyle:UIAlertControllerStyleAlert];
    for (int i = 0; i < count; i++) {
        // An alert button has one line; the rest of the label would be cut without a sign.
        NSString *label = [@(labels[i]) stringByReplacingOccurrencesOfString:@"\n" withString:@" · "];
        UIAlertActionStyle style = styles[i] == 1 ? UIAlertActionStyleCancel : styles[i] == 2 ? UIAlertActionStyleDestructive : UIAlertActionStyleDefault;
        UIAlertAction *action = [UIAlertAction actionWithTitle:label style:style handler:^(UIAlertAction *chosen) {
            [ROPlatformAlerts() removeObjectForKey:@(request)];
            done(request, i, nullptr);
        }];
        action.enabled = enabled[i] != 0;
        [alert addAction:action];
    }
    ROPlatformAlerts()[@(request)] = alert;
    ROPlatformPresentAlert(alert, request, done);
}

extern "C" void ROPlatformDismissAlert(int request) {
    dispatch_async(dispatch_get_main_queue(), ^{
        UIAlertController *alert = ROPlatformAlerts()[@(request)];
        [ROPlatformAlerts() removeObjectForKey:@(request)];
        if (alert) ROPlatformCloseAlert(alert);
    });
}

extern "C" bool ROPlatformIsDark() {
    return UIScreen.mainScreen.traitCollection.userInterfaceStyle == UIUserInterfaceStyleDark;
}

#pragma mark - Pages over the game

// Done, a swipe down, or the screen below closing: each ends with the page off the screen.
static void ROPlatformWatchPage(UIViewController *page, dispatch_block_t closed) {
    if (page.presentingViewController) ROPlatformLater(^{ ROPlatformWatchPage(page, closed); });
    else closed();
}

static void ROPlatformPresentPage(UIViewController *page, dispatch_block_t closed) {
    UIViewController *presenter = ROPlatformPresenter();
    if (!presenter || ROPlatformBusy(presenter)) {
        ROPlatformLater(^{ ROPlatformPresentPage(page, closed); });
        return;
    }
    [presenter presentViewController:page animated:YES completion:^{ ROPlatformWatchPage(page, closed); }];
}

extern "C" void ROPlatformOpenWebPage(int request, const char *url, ROPlatformDone done) {
    NSURL *page = [NSURL URLWithString:@(url)];
    if (!page) {
        done(request, 0, "iOS cannot read this address.");
        return;
    }
    SFSafariViewController *browser = [[SFSafariViewController alloc] initWithURL:page];
    browser.dismissButtonStyle = SFSafariViewControllerDismissButtonStyleClose;
    ROPlatformPresentPage(browser, ^{ done(request, 0, nullptr); });
}

@interface ROPlatformStoreDelegate : NSObject <SKStoreProductViewControllerDelegate>
@end

@implementation ROPlatformStoreDelegate
- (void)productViewControllerDidFinish:(SKStoreProductViewController *)page {
    [page.presentingViewController dismissViewControllerAnimated:YES completion:nil];
}
@end

// Apple's public lookup gives the App Store ID, so no project has to enter it.
static void ROPlatformFindApp(NSString *region, void (^found)(NSNumber *app, NSString *error)) {
    static NSNumber *known = nil;
    if (known) {
        found(known, nil);
        return;
    }
    NSURLComponents *lookup = [NSURLComponents componentsWithString:@"https://itunes.apple.com/lookup"];
    NSMutableArray *query = [NSMutableArray arrayWithObject:[NSURLQueryItem queryItemWithName:@"bundleId" value:NSBundle.mainBundle.bundleIdentifier]];
    if (region) [query addObject:[NSURLQueryItem queryItemWithName:@"country" value:region]];
    lookup.queryItems = query;
    NSURLRequest *ask = [NSURLRequest requestWithURL:lookup.URL cachePolicy:NSURLRequestUseProtocolCachePolicy timeoutInterval:15];
    [[NSURLSession.sharedSession dataTaskWithRequest:ask completionHandler:^(NSData *data, NSURLResponse *response, NSError *error) {
        NSDictionary *answer = data ? [NSJSONSerialization JSONObjectWithData:data options:0 error:nil] : nil;
        NSArray *results = [answer isKindOfClass:NSDictionary.class] ? answer[@"results"] : nil;
        NSNumber *app = [results.firstObject objectForKey:@"trackId"];
        dispatch_async(dispatch_get_main_queue(), ^{
            if (app) {
                known = app;
                found(app, nil);
            }
            else if (!results) found(nil, [@"The App Store did not answer. " stringByAppendingString:error.localizedDescription ?: @""]);
            // Without a region Apple looks in the United States only, so that comes second.
            else if (region) ROPlatformFindApp(nil, found);
            else found(nil, [@"The App Store does not list this game yet: " stringByAppendingString:NSBundle.mainBundle.bundleIdentifier]);
        });
    }] resume];
}

extern "C" void ROPlatformOpenStorePage(int request, ROPlatformDone done) {
    ROPlatformFindApp([NSLocale.currentLocale objectForKey:NSLocaleCountryCode], ^(NSNumber *app, NSString *error) {
        if (!app) {
            done(request, 0, error.UTF8String);
            return;
        }
        static ROPlatformStoreDelegate *delegate = [ROPlatformStoreDelegate new];
        SKStoreProductViewController *page = [SKStoreProductViewController new];
        page.delegate = delegate;
        // The page itself tells the player when it cannot load.
        [page loadProductWithParameters:@{SKStoreProductParameterITunesItemIdentifier: app} completionBlock:nil];
        ROPlatformPresentPage(page, ^{ done(request, 0, nullptr); });
    });
}

#pragma mark - Opening the app again

static NSString *const ROPlatformReopen = @"com.riseon.platform.reopen";

// iOS hides a notification that comes while the app is still open, and how long Unity takes to end the app depends on the game.
// So the app keeps moving it later for as long as it lives, and it comes soon after the app has really ended.
static void ROPlatformMoveReopen(UNNotificationContent *content, dispatch_block_t scheduled) {
    UNNotificationTrigger *soon = [UNTimeIntervalNotificationTrigger triggerWithTimeInterval:1.5 repeats:NO];
    UNNotificationRequest *reopen = [UNNotificationRequest requestWithIdentifier:ROPlatformReopen content:content trigger:soon];
    [UNUserNotificationCenter.currentNotificationCenter addNotificationRequest:reopen withCompletionHandler:^(NSError *error) { if (scheduled) scheduled(); }];
    // Not on the main thread, which stands still while the app ends.
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 300 * NSEC_PER_MSEC), dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{ ROPlatformMoveReopen(content, nil); });
}

// Without the player's permission it never shows, which is no error: the dialog already told them to open the app.
extern "C" void ROPlatformScheduleReopen(int request, const char *text, ROPlatformDone done) {
    UNMutableNotificationContent *content = [UNMutableNotificationContent new];
    content.body = @(text);
    ROPlatformMoveReopen(content, ^{ dispatch_async(dispatch_get_main_queue(), ^{ done(request, 0, nullptr); }); });
}

// The player may have opened the app by its icon instead.
extern "C" void ROPlatformClearReopen() {
    UNUserNotificationCenter *center = UNUserNotificationCenter.currentNotificationCenter;
    [center removePendingNotificationRequestsWithIdentifiers:@[ROPlatformReopen]];
    [center removeDeliveredNotificationsWithIdentifiers:@[ROPlatformReopen]];
}

#pragma mark - Leaving and coming back

// Calls once the player left the app and came back, or did not leave within five seconds.
extern "C" void ROPlatformWatchTrip(int request, ROPlatformDone done) {
    NSNotificationCenter *center = NSNotificationCenter.defaultCenter;
    __block bool left = false;
    __block id leaving = nil, returning = nil;
    dispatch_block_t end = ^{
        if (!returning) return;
        [center removeObserver:leaving];
        [center removeObserver:returning];
        leaving = returning = nil;
        done(request, 0, nullptr);
    };
    leaving = [center addObserverForName:UIApplicationDidEnterBackgroundNotification object:nil queue:nil usingBlock:^(NSNotification *note) { left = true; }];
    returning = [center addObserverForName:UIApplicationDidBecomeActiveNotification object:nil queue:nil usingBlock:^(NSNotification *note) { if (left) end(); }];
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 5 * NSEC_PER_SEC), dispatch_get_main_queue(), ^{ if (!left) end(); });
}

// Goes on while the device sleeps.
static int64_t ROPlatformNow() {
    mach_timebase_info_data_t timebase;
    mach_timebase_info(&timebase);
    return (int64_t)((long double)mach_continuous_time() * timebase.numer / timebase.denom / 1000000.0L);
}

// Resigning active is not leaving: Control Center, a permission prompt and a payment sheet do that too.
extern "C" void ROPlatformObservePlayer(ROPlatformVisibility changed) {
    static bool away = false;
    NSNotificationCenter *center = NSNotificationCenter.defaultCenter;
    [center addObserverForName:UIApplicationDidEnterBackgroundNotification object:nil queue:nil usingBlock:^(NSNotification *note) {
        if (away) return;
        away = true;
        changed(true, ROPlatformNow());
    }];
    [center addObserverForName:UIApplicationDidBecomeActiveNotification object:nil queue:nil usingBlock:^(NSNotification *note) {
        if (!away) return;
        away = false;
        changed(false, ROPlatformNow());
    }];
}

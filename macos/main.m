#import <Cocoa/Cocoa.h>
#import <ServiceManagement/ServiceManagement.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>
#import <WebKit/WebKit.h>
#import <JavaScriptCore/JavaScriptCore.h>
#import <CoreGraphics/CoreGraphics.h>

static NSString *root;
static NSUserDefaults *prefs;
static JSContext *world;
static NSCache *images;
static NSString *path(NSString *file) { return [root stringByAppendingPathComponent:file]; }
static NSString *readFile(NSString *name) {
    return [NSString stringWithContentsOfFile:path(name) encoding:NSUTF8StringEncoding error:NULL];
}
static JSValue *call(NSString *name, NSArray *args) {
    return [world[name] callWithArguments:args];
}
static NSPoint origin(NSPoint p, NSSize size, NSRect r) {
    return NSMakePoint(fmax(r.origin.x,fmin(p.x,r.origin.x+r.size.width-size.width)),
                       fmax(r.origin.y,fmin(p.y,r.origin.y+r.size.height-size.height)));
}
static NSArray *displays(void) {
    NSMutableArray *screens = [NSMutableArray array];
    for (NSScreen *s in NSScreen.screens) {
        NSRect r = s.visibleFrame;
        [screens addObject:@[@(r.origin.x),@(r.origin.y),@(r.size.width),@(r.size.height)]];
    }
    return screens;
}

#import "StickerFiles.h"
@protocol PetMenus
- (NSMenu *)petMenu:(NSInteger)i;
@end
@interface PetView : NSView
@property NSInteger index;

@property BOOL mirror;
@property(strong) NSImage *image;
@property(copy) NSString *current;
@end
@implementation PetView
- (BOOL)acceptsFirstMouse:(NSEvent *)e { return YES; }
- (void)mouseDown:(NSEvent *)e {
    NSPoint p=[self.window convertPointToScreen:e.locationInWindow];
    call(@"beginDrag",@[@(self.index),@(p.x),@(p.y),@(e.timestamp)]);
}
- (void)pointer:(NSEvent *)e method:(NSString *)method {
    NSPoint p=[self.window convertPointToScreen:e.locationInWindow];
    call(method,@[@(p.x),@(p.y),@(e.timestamp)]);
}
- (void)mouseDragged:(NSEvent *)e { [self pointer:e method:@"moveDrag"]; }
- (void)mouseUp:(NSEvent *)e {
    [self pointer:e method:@"releaseDrag"];
    [prefs setObject:[call(@"savePositions",@[]) toArray] forKey:@"positions"];
}
- (NSMenu *)menuForEvent:(NSEvent *)e {
    NSInteger who=[call(@"hit",@[@(self.index),@([self.window convertPointToScreen:e.locationInWindow].x)]) toInt32];
    return [(id<PetMenus>)NSApp.delegate petMenu:who];
}
- (void)displayFrame:(NSString *)key mirror:(BOOL)flip {
    if ([key isEqualToString:self.current] && self.mirror==flip) return;
    self.current=key; self.mirror=flip;
    NSImage *im=[images objectForKey:key];
    if (!im) {
        im=[[NSImage alloc] initWithContentsOfFile:framePath(key)];
        if (im) [images setObject:im forKey:key];
    }
    self.image=im;
    [self setNeedsDisplay:YES];
}
- (void)drawRect:(NSRect)r {
    NSRect b=self.bounds;
    NSSize s=self.image.size;
    if (!s.width || !s.height) return;
    CGFloat scale=fmin(b.size.width/s.width,b.size.height/s.height);
    if (self.mirror) {
        NSAffineTransform *t=[NSAffineTransform transform];
        [t translateXBy:b.size.width yBy:0]; [t scaleXBy:-1 yBy:1]; [t concat];
    }
    NSRect dst=NSMakeRect((b.size.width-scale*s.width)/2,0,scale*s.width,scale*s.height);
    [self.image drawInRect:dst fromRect:NSZeroRect operation:NSCompositingOperationCopy fraction:1];
}
@end

static NSPanel *panel(CGFloat w, CGFloat h) {
    NSPanel *p=[[NSPanel alloc] initWithContentRect:NSMakeRect(0,0,w,h)
        styleMask:NSWindowStyleMaskBorderless|NSWindowStyleMaskNonactivatingPanel backing:NSBackingStoreBuffered defer:NO];
    p.opaque=NO; p.backgroundColor=NSColor.clearColor; p.hasShadow=NO;
    p.level=NSFloatingWindowLevel;
    p.hidesOnDeactivate=NO; p.releasedWhenClosed=NO;
    p.collectionBehavior=NSWindowCollectionBehaviorCanJoinAllSpaces|NSWindowCollectionBehaviorFullScreenAuxiliary;
    return p;
}

@interface PetApp : NSObject <NSApplicationDelegate,WKScriptMessageHandler,WKURLSchemeHandler,PetMenus>
- (void)physicalEvent:(CGEventRef)event type:(CGEventType)type;
@end
static CGEventRef deskEvent(CGEventTapProxy proxy,CGEventType type,CGEventRef event,void *context){
    [(__bridge PetApp *)context physicalEvent:event type:type];
    return event;
}
@implementation PetApp {
    NSStatusItem *status;
    NSMutableArray *actors;
    NSPanel *desk;
    NSWindow *library;
    WKWebView *scene;
    NSPanel *bubbles[2];
    NSTimeInterval previous;
    BOOL ready,input,duoOn,deskOn,showCenter,webReady,hovering;
    NSString *pending;
    NSMutableDictionary *settings;
    NSPoint lastMouse,deskGrab;
    BOOL draggingDesk;
    NSUInteger lastButtons;
    BOOL keys[128];
    CFMachPortRef listener;
    NSArray *codes;
}
- (NSMenuItem *)item:(NSMenu *)menu label:(NSString *)title action:(SEL)selector {
    NSMenuItem *i=[menu addItemWithTitle:title action:selector keyEquivalent:@""];
    i.target=self; return i;
}
- (void)applicationDidFinishLaunching:(NSNotification *)note {
    if([NSRunningApplication runningApplicationsWithBundleIdentifier:NSBundle.mainBundle.bundleIdentifier].count>1){
        [NSApp terminate:nil];return;
    }
    root=NSBundle.mainBundle.resourcePath;
    prefs=NSUserDefaults.standardUserDefaults;
    users=[NSSearchPathForDirectoriesInDomains(NSApplicationSupportDirectory,NSUserDomainMask,YES).firstObject stringByAppendingPathComponent:@"YierPet/Stickers"];
    duoOn=![prefs boolForKey:@"duoOff"]; deskOn=[prefs boolForKey:@"deskOn"];
    settings=[@{@"layout":@"87",@"scale":@100,@"opacity":@100,@"top":@YES,@"projection":@NO,@"minutes":@30,
      @"paused":@([prefs boolForKey:@"paused"]),@"noPairs":@([prefs boolForKey:@"paused"]),@"bubu":@([prefs boolForKey:@"bubu"])} mutableCopy];
    [settings addEntriesFromDictionary:[prefs dictionaryForKey:@"options"]?:@{}];
    images=[NSCache new]; images.countLimit=72;
    world=[JSContext new];
    [world evaluateScript:[NSString stringWithFormat:@"%@\n%@",readFile(@"data.js"),readFile(@"world.js")]];
    if (world.exception || world[@"tick"].isUndefined) { NSLog(@"YierPet: %@",world.exception); [NSApp terminate:nil]; return; }
    status=[NSStatusBar.systemStatusBar statusItemWithLength:NSVariableStatusItemLength];
    status.button.title=@"一二 ♡ 布布";
    NSDictionary *bundle=[NSJSONSerialization JSONObjectWithData:[NSData dataWithContentsOfFile:path(@"library.json")] options:0 error:NULL];
    call(@"loadLibrary",@[bundle,[prefs dictionaryForKey:@"library"]?:@{}]);
    actors=[NSMutableArray array];
    for (int i=0;i<3;i++) {
        CGFloat w=i==2?218:148;
        NSPanel *p=panel(w,w);
        PetView *v=[[PetView alloc] initWithFrame:NSMakeRect(0,0,w,w)];
        v.index=i; p.contentView=v; [actors addObject:p];
        if(i<2){
            NSPanel *bubble=panel(220,56);bubble.ignoresMouseEvents=YES;
            NSTextField *text=[NSTextField wrappingLabelWithString:@""];
            text.alignment=NSTextAlignmentCenter;text.font=[NSFont systemFontOfSize:14 weight:NSFontWeightMedium];
            text.textColor=[NSColor colorWithRed:.28 green:.19 blue:.14 alpha:1];
            text.frame=NSMakeRect(8,5,204,44);bubble.contentView.wantsLayer=YES;
            bubble.contentView.layer.backgroundColor=[NSColor colorWithRed:1 green:.97 blue:.89 alpha:.98].CGColor;
            bubble.contentView.layer.cornerRadius=14;[bubble.contentView addSubview:text];bubbles[i]=bubble;
        }
    }
    codes=[[readFile(@"keys.txt") stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet] componentsSeparatedByString:@" "];
    call(@"configure",@[displays(),[prefs arrayForKey:@"positions"]?:@[],@YES]);
    [self refresh];
    [NSTimer scheduledTimerWithTimeInterval:1.0/60 target:self selector:@selector(tick:) userInfo:nil repeats:YES];
    [NSTimer scheduledTimerWithTimeInterval:30 target:self selector:@selector(health:) userInfo:nil repeats:YES];
}
- (void)applicationDidChangeScreenParameters:(NSNotification *)note {
    if (!world || !actors || !NSScreen.screens.count) return;
    call(@"configure",@[displays(),[call(@"savePositions",@[]) toArray],@(![settings[@"paused"] boolValue])]);
    [self applyDesk];
}
- (void)applicationWillTerminate:(NSNotification *)note {
    if (actors) [prefs setObject:[call(@"savePositions",@[]) toArray] forKey:@"positions"];
}
- (void)toggleDuo:(id)sender { duoOn=!duoOn; call(@"stop",@[]); [self refresh]; }
- (void)toggleDesk:(id)sender { deskOn=!deskOn; [self refresh]; }
- (void)health:(NSTimer *)timer {
    if(!duoOn)return;
    NSString *app=[settings[@"Slacking"] boolValue]?@"":NSWorkspace.sharedWorkspace.frontmostApplication.localizedName;
    call(@"checkHealth",@[@(NSProcessInfo.processInfo.systemUptime),@([NSCalendar.currentCalendar component:NSCalendarUnitHour fromDate:NSDate.date]),
        @(CGEventSourceSecondsSinceLastEventType(kCGEventSourceStateCombinedSessionState,kCGAnyInputEventType)),app?:@"",settings]);
}
#import "Controls.h"
- (void)quit:(id)sender { [NSApp terminate:nil]; }
- (void)recall:(id)sender {
    NSArray *all=NSScreen.screens;
    for (NSUInteger i=0;i<all.count;i++) {
        NSScreen *s=all[i];
        if (!NSPointInRect(NSEvent.mouseLocation,s.frame)) continue;
        [world evaluateScript:[NSString stringWithFormat:@"recall(screens[%lu])",(unsigned long)i]];
        [prefs setObject:[call(@"savePositions",@[]) toArray] forKey:@"positions"];
        break;
    }
}
- (void)refresh {
    call(@"options",@[settings]);
    [prefs setObject:settings forKey:@"options"];
    [prefs setBool:!duoOn forKey:@"duoOff"];
    [prefs setBool:deskOn forKey:@"deskOn"];
    if(!duoOn){[bubbles[0] orderOut:nil];[bubbles[1] orderOut:nil];}
    if (!duoOn) for (NSPanel *p in actors) [p orderOut:nil];
    if (deskOn && !desk) [self createDesk];
    if (deskOn) [desk orderFrontRegardless];
    else { [desk orderOut:nil]; input=NO; }
    if(!input&&listener){
        CFMachPortInvalidate(listener);CFRelease(listener);listener=NULL;
    }
    [self applyDesk];
    status.menu=[self petMenu:-1];
    [self send:@"pet-preferences" value:[self preferences]];
    [self updateCenter];
    [self send:@"pet-input-enabled" value:@(input)];
    [self send:@"pet-visible" value:@(deskOn)];
}
- (void)tick:(NSTimer *)timer {
    NSTimeInterval time=NSProcessInfo.processInfo.systemUptime;
    double dt=fmin(time-previous,.1); previous=time;
    if (duoOn) {
        NSArray *rows=[call(@"tick",@[@(dt)]) toArray];

        BOOL visible[3]={NO,NO,NO};
        for (NSArray *row in rows) {
            NSInteger i=[row[0] integerValue];
            visible[i]=YES;
            NSPanel *p=actors[i]; PetView *v=(PetView *)p.contentView;
            [v displayFrame:row[3] mirror:[row[4] boolValue]];
            NSPoint pos=NSMakePoint(round([row[1] doubleValue]),round([row[2] doubleValue]));
            if (!NSEqualPoints(p.frame.origin,pos)) [p setFrameOrigin:pos];
            if (!p.isVisible) [p orderFrontRegardless];
            if(i<2){
                NSPanel *bubble=bubbles[i];
                if([row[5] length]){
                    NSTextField *label=bubble.contentView.subviews.firstObject;
                    if(![label.stringValue isEqual:row[5]])label.stringValue=row[5];
                    NSRect r=(p.screen?:NSScreen.screens[0]).visibleFrame;
                    [bubble setFrameOrigin:origin(NSMakePoint(pos.x-36,pos.y+146),bubble.frame.size,r)];
                    if(!bubble.isVisible)[bubble orderFrontRegardless];
                }else if(bubble.isVisible)[bubble orderOut:nil];
            }
        }
        for(int i=0;i<2;i++)if(!visible[i]&&bubbles[i].isVisible)[bubbles[i] orderOut:nil];
        for (int i=0;i<3;i++) if (!visible[i] && [actors[i] isVisible]) [actors[i] orderOut:nil];
    }
    if (draggingDesk) {
        NSPoint p=NSEvent.mouseLocation;
        if (NSEvent.pressedMouseButtons&1)
            [desk setFrameOrigin:NSMakePoint(p.x-deskGrab.x,p.y-deskGrab.y)];
        else {
            draggingDesk=NO;
            NSScreen *s=desk.screen?:NSScreen.screens[0];
            [desk setFrameOrigin:origin(desk.frame.origin,desk.frame.size,s.visibleFrame)];
            [self saveDesk];
        }
    }
    if(deskOn&&ready&&desk.ignoresMouseEvents){
        NSPoint p=[desk convertPointFromScreen:NSEvent.mouseLocation];
        BOOL inside=NSPointInRect(p,desk.contentView.bounds);
        if(inside||hovering)[self send:@"pet-pass-through-cursor" value:inside?@{@"x":@(p.x/desk.frame.size.width),@"y":@(1-p.y/desk.frame.size.height)}:NSNull.null];
        hovering=inside;
    }
    if (deskOn && ready && input) [self readInput];
}
- (WKWebView *)browser:(NSString *)page inWindow:(NSWindow *)w {
    WKWebViewConfiguration *c=[WKWebViewConfiguration new];
    if([page isEqual:@"library.html"])[c setURLSchemeHandler:self forURLScheme:@"sticker"];
    [c.userContentController addScriptMessageHandler:self name:@"pet"];
    if ([page isEqualToString:@"scene.html"]) {
        WKUserScript *bridge=[[WKUserScript alloc] initWithSource:readFile(@"bridge.js")
            injectionTime:WKUserScriptInjectionTimeAtDocumentStart forMainFrameOnly:YES];
        [c.userContentController addUserScript:bridge];
    }
    WKWebView *web=[[WKWebView alloc] initWithFrame:w.contentView.bounds configuration:c];
    w.contentView=web;
    web.underPageBackgroundColor=NSColor.clearColor;
    if ([web respondsToSelector:NSSelectorFromString(@"_setDrawsBackground:")])
        [web setValue:@NO forKey:@"drawsBackground"];
    [web loadFileURL:[NSURL fileURLWithPath:path(page)] allowingReadAccessToURL:[NSURL fileURLWithPath:root]];
    return web;
}
- (void)openLibrary:(id)sender {
    showCenter=[sender isEqual:@"center"];
    if (!library) {
        library=[[NSWindow alloc] initWithContentRect:NSMakeRect(0,0,920,680)
            styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable|NSWindowStyleMaskResizable
            backing:NSBackingStoreBuffered defer:NO];
        library.title=@"一二和布布 · 表情与互动"; library.releasedWhenClosed=NO;
        [self browser:@"library.html" inWindow:library]; [library center];
    }
    [self updateCenter];[self loadPage];
    [NSApp activateIgnoringOtherApps:YES]; [library makeKeyAndOrderFront:nil];
}
- (void)placeDesk:(NSScreen *)s {
    NSRect r=s.visibleFrame;
    NSPoint p=NSMakePoint(r.origin.x+r.size.width-360,r.origin.y+208);
    [desk setFrameOrigin:origin(p,desk.frame.size,r)];[self saveDesk];
}
- (void)createDesk {
    desk=panel(336,280);
    NSString *saved=[prefs stringForKey:@"deskPosition"];
    if(saved)[desk setFrameOrigin:NSPointFromString(saved)];else [self placeDesk:NSScreen.screens[0]];
    scene=[self browser:@"scene.html" inWindow:desk];
}
- (NSDictionary *)preferences {
    return @{@"character":[settings[@"bubu"] boolValue]?@"布布":@"一二",
      @"keyboardLayout":settings[@"layout"],@"opacity":settings[@"opacity"],@"keyProjection":settings[@"projection"],@"devicesFacePet":settings[@"face"]?:@NO,
      @"restReminder":@{@"enabled":settings[@"rest"]?:@NO,@"minutes":settings[@"minutes"],@"condition":[settings[@"fixed"] boolValue]?@"interval":@"noFishing"}};
}
- (void)send:(NSString *)name value:(id)value {
    if (!ready && ![name isEqualToString:@"settings"]) return;
    NSData *data=[NSJSONSerialization dataWithJSONObject:@{@"event":name,@"payload":value} options:0 error:NULL];
    NSString *packet=[[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding];
    [scene evaluateJavaScript:[NSString stringWithFormat:@"receivePet(%@)",packet] completionHandler:nil];
}
- (void)userContentController:(WKUserContentController *)controller didReceiveScriptMessage:(WKScriptMessage *)message {
    if(!message.frameInfo.isMainFrame||!message.frameInfo.request.URL.isFileURL)return;
    if(message.webView==library.contentView&&[message.frameInfo.request.URL.path isEqual:path(@"library.html")]&&[message.body isKindOfClass:NSDictionary.class]){
        [self handle:message.body];return;
    }
    if(message.webView==scene&&[message.body isKindOfClass:NSString.class]){
        NSString *key=message.body;
        if ([key isEqualToString:@"get_pet_settings"])
            [self send:@"settings" value:@{@"preferences":[self preferences],@"inputEnabled":@(input)}];
        else if ([key isEqualToString:@"ready"]) { ready=YES; [self refresh]; if(pending){[self send:@"pet-interact" value:pending];pending=nil;} }
        else if ([key isEqualToString:@"start_pet_dragging"]) {
            NSPoint p=NSEvent.mouseLocation;
            deskGrab=NSMakePoint(p.x-desk.frame.origin.x,p.y-desk.frame.origin.y);
            draggingDesk=YES;
        }
        else if ([key isEqualToString:@"open_pet_menu"])
            [status.menu popUpMenuPositioningItem:nil atLocation:NSEvent.mouseLocation inView:nil];
    }
}
- (void)toggleInput:(id)sender {
    if (input) input=NO;
    else {
        if (!CGPreflightListenEventAccess() && !CGRequestListenEventAccess()) {
            NSAlert *alert=[NSAlert new];
            alert.messageText=@"键鼠陪伴需要输入监控权限";
            alert.informativeText=@"如需跟随敲键，请在系统设置 → 隐私与安全性 → 输入监控中允许一二和布布，重新打开应用后再勾选。双人桌宠无需此权限。";
            [alert runModal]; return;
        }
        input=YES; deskOn=YES; lastMouse=NSEvent.mouseLocation; lastButtons=0;
        memset(keys,0,sizeof(keys));
        // A listen-only tap catches quick taps between rendering frames.
        CGEventMask mask=CGEventMaskBit(kCGEventKeyDown)|CGEventMaskBit(kCGEventKeyUp)|
            CGEventMaskBit(kCGEventLeftMouseDown)|CGEventMaskBit(kCGEventLeftMouseUp)|
            CGEventMaskBit(kCGEventRightMouseDown)|CGEventMaskBit(kCGEventRightMouseUp)|
            CGEventMaskBit(kCGEventOtherMouseDown)|CGEventMaskBit(kCGEventOtherMouseUp);
        listener=CGEventTapCreate(kCGSessionEventTap,kCGTailAppendEventTap,kCGEventTapOptionListenOnly,mask,deskEvent,(__bridge void *)self);
        if(listener){
            CFRunLoopSourceRef source=CFMachPortCreateRunLoopSource(NULL,listener,0);
            CFRunLoopAddSource(CFRunLoopGetMain(),source,kCFRunLoopCommonModes);CFRelease(source);
        }
    }
    [self refresh];
}
- (void)physicalEvent:(CGEventRef)event type:(CGEventType)type {
    if(!input||!ready||!event||type==kCGEventTapDisabledByTimeout||type==kCGEventTapDisabledByUserInput)return;
    if(type==kCGEventKeyDown||type==kCGEventKeyUp){
        NSUInteger i=CGEventGetIntegerValueField(event,kCGKeyboardEventKeycode);
        BOOL down=type==kCGEventKeyDown;
        if(i>=codes.count||i>=128||[codes[i] isEqual:@"-"]||keys[i]==down)return;
        keys[i]=down;
        [self send:@"pet-input" value:@{@"kind":@"backgroundKey",@"code":codes[i],@"down":@(down)}];
    }else{
        NSUInteger i=CGEventGetIntegerValueField(event,kCGMouseEventButtonNumber);
        BOOL down=type==kCGEventLeftMouseDown||type==kCGEventRightMouseDown||type==kCGEventOtherMouseDown;
        if(i>=3||((lastButtons>>i)&1)==down)return;
        lastButtons^=1ul<<i;
        [self send:@"pet-input" value:@{@"kind":@"mouseButton",@"button":@[@"left",@"right",@"middle"][i],@"down":@(down)}];
    }
}
- (void)readInput {
    // Read only physical state changes, never text, clipboard or window titles.
    if (!CGPreflightListenEventAccess()) { input=NO; [self refresh]; return; }
    for (NSUInteger i=0;i<codes.count && i<128;i++) {
        if ([codes[i] isEqualToString:@"-"]) continue;
        BOOL down=CGEventSourceKeyState(kCGEventSourceStateCombinedSessionState,(CGKeyCode)i);
        if (keys[i]==down) continue;
        keys[i]=down;
        [self send:@"pet-input" value:@{@"kind":@"backgroundKey",@"code":codes[i],@"down":@(down)}];
    }
    NSPoint p=NSEvent.mouseLocation;
    if (!NSEqualPoints(p,lastMouse))
        [self send:@"pet-input" value:@{@"kind":@"mouse",@"dx":@(p.x-lastMouse.x),@"dy":@(lastMouse.y-p.y)}];
    lastMouse=p;
    NSUInteger buttons=NSEvent.pressedMouseButtons;
    for (int i=0;i<3;i++) if ((buttons^lastButtons)&(1<<i))
        [self send:@"pet-input" value:@{@"kind":@"mouseButton",@"button":@[@"left",@"right",@"middle"][i],@"down":@((buttons>>i)&1)}];
    lastButtons=buttons;
}
@end

int main(void) {
    @autoreleasepool {
        NSApplication *app=[NSApplication sharedApplication];
        __attribute__((objc_precise_lifetime)) PetApp *delegate=[PetApp new];
        app.delegate=delegate;
        [app run];
        return 0;
    }
}

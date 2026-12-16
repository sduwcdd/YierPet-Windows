#import <Cocoa/Cocoa.h>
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

@interface PetView : NSView
@property NSInteger index;
@property NSPoint grab;
@property BOOL mirror;
@property(strong) NSImage *image;
@property(copy) NSString *current;
@end
@implementation PetView
- (BOOL)acceptsFirstMouse:(NSEvent *)e { return YES; }
- (void)mouseDown:(NSEvent *)e {
    self.grab = e.locationInWindow;
    call(@"beginDrag",@[@(self.index)]);
}
- (void)mouseDragged:(NSEvent *)e {
    NSPoint p = NSEvent.mouseLocation;
    [self.window setFrameOrigin:NSMakePoint(p.x-self.grab.x,p.y-self.grab.y)];
}
- (void)mouseUp:(NSEvent *)e {
    NSPoint p = self.window.frame.origin;
    call(@"drop",@[@(self.index),@(p.x),@(p.y)]);
    [prefs setObject:[call(@"savePositions",@[]) toArray] forKey:@"positions"];
}
- (void)displayFrame:(NSString *)key mirror:(BOOL)flip {
    if ([key isEqualToString:self.current] && self.mirror==flip) return;
    self.current=key; self.mirror=flip;
    NSImage *im=[images objectForKey:key];
    if (!im) {
        im=[[NSImage alloc] initWithContentsOfFile:path([NSString stringWithFormat:@"frames/%@.png",key])];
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

@interface PetApp : NSObject <NSApplicationDelegate,WKScriptMessageHandler>
@end
@implementation PetApp {
    NSStatusItem *status;
    NSMutableArray *actors;
    NSPanel *desk;
    NSWindow *library;
    WKWebView *scene;
    NSMenuItem *duoItem,*deskItem,*inputItem,*autoItem;
    NSTimeInterval previous;
    BOOL ready, input, duoOn, deskOn, autoOn;
    NSPoint lastMouse,deskGrab;
    BOOL draggingDesk,pendingSnack;
    NSUInteger lastButtons;
    BOOL keys[128];
    NSArray *codes;
}
- (NSMenuItem *)item:(NSMenu *)menu label:(NSString *)title action:(SEL)selector {
    NSMenuItem *i=[menu addItemWithTitle:title action:selector keyEquivalent:@""];
    i.target=self; return i;
}
- (void)applicationDidFinishLaunching:(NSNotification *)note {
    root=NSBundle.mainBundle.resourcePath;
    prefs=NSUserDefaults.standardUserDefaults;
    duoOn=![prefs boolForKey:@"duoOff"]; deskOn=[prefs boolForKey:@"deskOn"]; autoOn=![prefs boolForKey:@"paused"];
    images=[NSCache new]; images.countLimit=72;
    world=[JSContext new];
    [world evaluateScript:[NSString stringWithFormat:@"%@\n%@",readFile(@"data.js"),readFile(@"world.js")]];
    if (world.exception || world[@"tick"].isUndefined) { NSLog(@"YierPet: %@",world.exception); [NSApp terminate:nil]; return; }
    status=[NSStatusBar.systemStatusBar statusItemWithLength:NSVariableStatusItemLength];
    status.button.title=@"一二 ♡ 布布";
    NSMenu *menu=[NSMenu new]; status.menu=menu;
    duoItem=[self item:menu label:@"双人桌宠" action:@selector(toggleDuo:)];
    autoItem=[self item:menu label:@"自主活动与互动" action:@selector(toggleAuto:)];
    [self item:menu label:@"表情与互动…" action:@selector(openLibrary:)];
    [self item:menu label:@"召回到鼠标所在屏幕" action:@selector(recall:)];
    [menu addItem:NSMenuItem.separatorItem];
    deskItem=[self item:menu label:@"键鼠陪伴" action:@selector(toggleDesk:)];
    inputItem=[self item:menu label:@"响应全局键鼠" action:@selector(toggleInput:)];
    [self item:menu label:@"一二 / 布布换班" action:@selector(switchPet:)];
    [self item:menu label:@"吃泡面" action:@selector(noodle:)];
    [menu addItem:NSMenuItem.separatorItem];
    [self item:menu label:@"退出一二和布布" action:@selector(quit:)];
    actors=[NSMutableArray array];
    for (int i=0;i<3;i++) {
        CGFloat w=i==2?218:148;
        NSPanel *p=panel(w,w);
        PetView *v=[[PetView alloc] initWithFrame:NSMakeRect(0,0,w,w)];
        v.index=i; p.contentView=v; [actors addObject:p];
        NSMenu *popup=[NSMenu new];
        [self item:popup label:@"表情与互动…" action:@selector(openLibrary:)];
        [self item:popup label:@"召回到鼠标所在屏幕" action:@selector(recall:)];
        [self item:popup label:@"自主活动与互动 开 / 关" action:@selector(toggleAuto:)];
        v.menu=popup;
    }
    codes=[[readFile(@"keys.txt") stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet] componentsSeparatedByString:@" "];
    call(@"configure",@[displays(),[prefs arrayForKey:@"positions"]?:@[],@(autoOn)]);
    [self refresh];
    [NSTimer scheduledTimerWithTimeInterval:1.0/30 target:self selector:@selector(tick:) userInfo:nil repeats:YES];
}
- (void)applicationDidChangeScreenParameters:(NSNotification *)note {
    if (!world || !actors || !NSScreen.screens.count) return;
    call(@"configure",@[displays(),[call(@"savePositions",@[]) toArray],@(autoOn)]);
    if (desk) [self placeDesk:desk.screen?:NSScreen.screens[0]];
}
- (void)applicationWillTerminate:(NSNotification *)note {
    if (actors) [prefs setObject:[call(@"savePositions",@[]) toArray] forKey:@"positions"];
}
- (void)toggleDuo:(id)sender { duoOn=!duoOn; call(@"stop",@[]); [self refresh]; }
- (void)toggleDesk:(id)sender { deskOn=!deskOn; [self refresh]; }
- (void)toggleAuto:(id)sender {
    autoOn=!autoOn; [world evaluateScript:autoOn?@"auto=true":@"auto=false;stop()"]; [self refresh];
}
- (void)quit:(id)sender { [NSApp terminate:nil]; }
- (void)recall:(id)sender {
    NSArray *all=NSScreen.screens;
    for (NSUInteger i=0;i<all.count;i++) {
        NSScreen *s=all[i];
        if (!NSPointInRect(NSEvent.mouseLocation,s.frame)) continue;
        [world evaluateScript:[NSString stringWithFormat:@"recall(screens[%lu])",(unsigned long)i]];
        if (desk) [self placeDesk:s];
        break;
    }
}
- (void)refresh {
    duoItem.state=duoOn; deskItem.state=deskOn; autoItem.state=autoOn;
    [prefs setBool:!duoOn forKey:@"duoOff"];
    [prefs setBool:deskOn forKey:@"deskOn"]; [prefs setBool:!autoOn forKey:@"paused"];
    if (!duoOn) for (NSPanel *p in actors) [p orderOut:nil];
    if (deskOn && !desk) [self createDesk];
    if (deskOn) [desk orderFrontRegardless];
    else { [desk orderOut:nil]; input=NO; }
    inputItem.state=input;
    [self send:@"pet-input-enabled" value:@(input)];
    [self send:@"pet-visible" value:@(deskOn)];
}
- (void)tick:(NSTimer *)timer {
    NSTimeInterval time=NSProcessInfo.processInfo.systemUptime;
    double dt=fmin(time-previous,.1); previous=time;
    if (duoOn) {
        NSArray *rows=[call(@"tick",@[@(dt)]) toArray];
        if (!rows.count) return;
        BOOL visible[3]={NO,NO,NO};
        for (NSArray *row in rows) {
            NSInteger i=[row[0] integerValue];
            visible[i]=YES;
            NSPanel *p=actors[i]; PetView *v=(PetView *)p.contentView;
            [v displayFrame:row[3] mirror:[row[4] boolValue]];
            NSPoint pos=NSMakePoint(round([row[1] doubleValue]),round([row[2] doubleValue]));
            if (!NSEqualPoints(p.frame.origin,pos)) [p setFrameOrigin:pos];
            if (!p.isVisible) [p orderFrontRegardless];
        }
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
        }
    }
    if (deskOn && ready && input) [self readInput];
}
- (WKWebView *)browser:(NSString *)page inWindow:(NSWindow *)w {
    WKWebViewConfiguration *c=[WKWebViewConfiguration new];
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
    if (!library) {
        library=[[NSWindow alloc] initWithContentRect:NSMakeRect(0,0,800,590)
            styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable|NSWindowStyleMaskResizable
            backing:NSBackingStoreBuffered defer:NO];
        library.title=@"一二和布布 · 表情与互动"; library.releasedWhenClosed=NO;
        [self browser:@"library.html" inWindow:library]; [library center];
    }
    [NSApp activateIgnoringOtherApps:YES]; [library makeKeyAndOrderFront:nil];
}
- (void)placeDesk:(NSScreen *)s {
    NSRect r=s.visibleFrame;
    NSPoint p=NSMakePoint(r.origin.x+r.size.width-360,r.origin.y+208);
    [desk setFrameOrigin:origin(p,desk.frame.size,r)];
}
- (void)createDesk {
    desk=panel(336,280);
    [self placeDesk:NSScreen.screens[0]];
    scene=[self browser:@"scene.html" inWindow:desk];
}
- (NSDictionary *)preferences {
    return @{@"character":[prefs boolForKey:@"bubu"]?@"布布":@"一二",
      @"keyboardLayout":@"87", @"opacity":@100, @"keyProjection":@YES, @"devicesFacePet":@NO,
      @"restReminder":@{@"enabled":@NO,@"minutes":@30,@"condition":@"noFishing"}};
}
- (void)send:(NSString *)name value:(id)value {
    if (!ready && ![name isEqualToString:@"settings"]) return;
    NSData *data=[NSJSONSerialization dataWithJSONObject:@{@"event":name,@"payload":value} options:0 error:NULL];
    NSString *packet=[[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding];
    [scene evaluateJavaScript:[NSString stringWithFormat:@"receivePet(%@)",packet] completionHandler:nil];
}
- (void)switchPet:(id)sender {
    [prefs setBool:![prefs boolForKey:@"bubu"] forKey:@"bubu"];
    if (!deskOn) [self toggleDesk:nil];
    [self send:@"pet-preferences" value:[self preferences]];
}
- (void)noodle:(id)sender { if (!deskOn) [self toggleDesk:nil]; if (ready) [self send:@"pet-interact" value:@"noodle"]; else pendingSnack=YES; }
- (void)userContentController:(WKUserContentController *)controller didReceiveScriptMessage:(WKScriptMessage *)message {
    if (!message.frameInfo.isMainFrame || !message.frameInfo.request.URL.isFileURL ||
        ![message.body isKindOfClass:NSString.class]) return;
    NSString *key=message.body;
    if (message.webView==library.contentView) {
        if (!duoOn) [self toggleDuo:nil];
        BOOL ok=[call(@"request",@[key]) toBool];
        [message.webView evaluateJavaScript:ok?@"notice(true)":@"notice(false)" completionHandler:nil];
    } else if (message.webView==scene) {
        if ([key isEqualToString:@"get_pet_settings"])
            [self send:@"settings" value:@{@"preferences":[self preferences],@"inputEnabled":@(input)}];
        else if ([key isEqualToString:@"ready"]) { ready=YES; [self refresh]; if (pendingSnack) { pendingSnack=NO; [self noodle:nil]; } }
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
    }
    [self refresh];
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

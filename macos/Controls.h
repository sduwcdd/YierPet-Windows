// Native menus and the local WebKit companion center share the same settings.
- (NSMenuItem *)entry:(NSMenu *)m title:(NSString *)title key:(NSString *)key {
    NSMenuItem *item=[self item:m label:title action:@selector(selectItem:)];
    item.representedObject=key;
    return item;
}
- (NSMenu *)group:(NSMenu *)m title:(NSString *)title {
    NSMenu *sub=[NSMenu new];
    [m addItemWithTitle:title action:nil keyEquivalent:@""].submenu=sub;
    return sub;
}
- (NSMenu *)petMenu:(NSInteger)i {
    NSMenu *m=[NSMenu new];
    [self entry:m title:@"陪伴中心…" key:@"center"];
    [self entry:m title:@"双人桌宠" key:@"duo"].state=duoOn;
    [self entry:m title:@"键鼠陪伴" key:@"desk"].state=deskOn;
    [m addItem:NSMenuItem.separatorItem];
    [self entry:m title:@"表情与互动 · 上传 / 编辑…" key:@"library"];
    if(i>=0&&i<2){
        NSArray *groups=[call(@"menuEntries",@[@(i)]) toArray];
        for(int j=0;j<3;j++){
            NSMenu *sub=[self group:m title:@[@"切换动作",@"原表情关联互动",@"和对方互动"][j]];
            if(!j)for(NSString *k in @[@"idle",@"left",@"right"])
                [self entry:sub title:@{@"idle":@"休息",@"left":@"向左走",@"right":@"向右走"}[k] key:k].tag=i;
            for(NSArray *row in groups[j])[self entry:sub title:row[1] key:row[0]].tag=j?-2:i;
        }
    }
    [self entry:m title:@"显示一二" key:@"hideYier"].state=![settings[@"hideYier"] boolValue];
    [self entry:m title:@"显示布布" key:@"hideBubu"].state=![settings[@"hideBubu"] boolValue];
    [self entry:m title:@"布布跟着一二" key:@"follow"].state=[settings[@"follow"] boolValue];
    [self entry:m title:@"自动情侣互动" key:@"noPairs"].state=![settings[@"noPairs"] boolValue];
    [self entry:m title:@"暂停随机行为" key:@"paused"].state=[settings[@"paused"] boolValue];
    [self entry:m title:@"召回到鼠标所在屏幕" key:@"recall"];
    NSMenu *health=[self group:m title:@"健康提醒"],*tests=[self group:m title:@"测试提醒"];
    NSDictionary *titles=@{@"Sedentary":@"久坐",@"Water":@"喝水",@"LateNight":@"深夜",@"Slacking":@"视频停留"};
    for(NSString *key in @[@"Sedentary",@"Water",@"LateNight",@"Slacking"]){
        [self entry:health title:titles[key] key:key].state=![settings[key] boolValue];
        [self entry:tests title:titles[key] key:[@"test-" stringByAppendingString:key]];
    }
    [m addItem:NSMenuItem.separatorItem];
    [self entry:m title:@"响应全局键鼠" key:@"input"].state=input;
    BOOL b=[settings[@"bubu"] boolValue];
    [self entry:m title:b?@"换一二上班":@"换布布上班" key:@"bubu"];
    NSMenu *snacks=[self group:m title:@"键鼠互动"];
    NSArray *labels=@[@"吃泡面",@"吃鸡腿",@"喝热茶",@"喝珍珠奶茶",@"揉脸",@"伸懒腰",@"吹口哨",b?@"抠鼻子":@"补妆"];
    int n=0;
    for(NSString *key in @[@"noodle",@"drumstick",@"tea",@"boba",@"cheekRub",@"stretch",@"whistle",b?@"nosePick":@"makeup"])
        [self entry:snacks title:labels[n++] key:[@"snack-" stringByAppendingString:key]];
    [self entry:m title:@"鼠标穿透" key:@"through"].state=[settings[@"through"] boolValue];
    [self entry:m title:@"重置键鼠位置" key:@"reset"];
    [m addItem:NSMenuItem.separatorItem];
    [self item:m label:@"退出一二和布布" action:@selector(quit:)];
    return m;
}
- (void)selectItem:(NSMenuItem *)item {
    NSString *k=item.representedObject;
    if(item.tag==-2){call(@"request",@[k]);return;}
    if([k hasPrefix:@"wx-"]||[k hasPrefix:@"gsp-"]||[k hasPrefix:@"user-"]||[k hasPrefix:@"tn-"]||[@[@"left",@"right",@"idle"] containsObject:k]){
        call(@"action",@[@(item.tag),k]);return;
    }
    [self control:k value:nil];
}
- (void)control:(NSString *)k value:(id)value {
    if([k isEqual:@"library"]||[k isEqual:@"center"]){[self openLibrary:k];return;}
    if([k isEqual:@"duo"]){[self toggleDuo:nil];return;}
    if([k isEqual:@"desk"]){[self toggleDesk:nil];return;}
    if([k isEqual:@"input"]){[self toggleInput:nil];[self updateCenter];return;}
    if([k isEqual:@"login"]){
        SMAppService *service=SMAppService.mainAppService;
        NSError *error=nil;
        if(service.status==SMAppServiceStatusEnabled||service.status==SMAppServiceStatusRequiresApproval)[service unregisterAndReturnError:&error];
        else [service registerAndReturnError:&error];
        if(error)[[NSAlert alertWithError:error] runModal];
        else if(service.status==SMAppServiceStatusRequiresApproval)[SMAppService openSystemSettingsLoginItems];
    }else if([k isEqual:@"recall"]){
        duoOn=YES;settings[@"hideBubu"]=@NO;settings[@"hideYier"]=@NO;
        [self recall:nil];
    }else if([k isEqual:@"reset"]){
        [self placeDesk:desk.screen?:NSScreen.screens[0]];
    }else if([k hasPrefix:@"snack-"]){
        deskOn=YES;pending=[k substringFromIndex:6];
        if(ready){[self send:@"pet-interact" value:pending];pending=nil;}
    }else if([k hasPrefix:@"test-"]){
        duoOn=YES;call(@"remind",@[[k substringFromIndex:5]]);
    }else{
        settings[k]=value?:@(![settings[k] boolValue]);
        if([k isEqual:@"bubu"])deskOn=YES;
        if([settings[@"hideYier"] boolValue]&&[settings[@"hideBubu"] boolValue])settings[k]=@NO;
    }
    [self refresh];
}
- (void)saveDesk {if(desk)[prefs setObject:NSStringFromPoint(desk.frame.origin) forKey:@"deskPosition"];}
- (void)applyDesk {
    if(!desk)return;
    CGFloat scale=[settings[@"scale"] doubleValue]/100;
    NSRect r=desk.frame;r.size=NSMakeSize(336*scale,280*scale);
    r.origin=origin(r.origin,r.size,(desk.screen?:NSScreen.screens[0]).visibleFrame);
    [desk setFrame:r display:YES];desk.level=[settings[@"top"] boolValue]?NSFloatingWindowLevel:NSNormalWindowLevel;
    desk.ignoresMouseEvents=[settings[@"through"] boolValue];
    if(!desk.ignoresMouseEvents&&hovering){[self send:@"pet-pass-through-cursor" value:NSNull.null];hovering=NO;}
}
- (void)web:(NSString *)function data:(id)data {
    if(!webReady)return;
    NSData *bytes=[NSJSONSerialization dataWithJSONObject:@[data] options:0 error:NULL];
    NSString *json=[[NSString alloc] initWithData:bytes encoding:NSUTF8StringEncoding];
    [(WKWebView *)library.contentView evaluateJavaScript:[NSString stringWithFormat:@"%@(%@[0])",function,json] completionHandler:nil];
}
- (void)updateCenter {
    if(!webReady)return;
    NSMutableDictionary *o=[settings mutableCopy];
    o[@"duo"]=@(duoOn);o[@"desk"]=@(deskOn);o[@"input"]=@(input);
    SMAppServiceStatus state=SMAppService.mainAppService.status;
    o[@"login"]=@(state==SMAppServiceStatusEnabled||state==SMAppServiceStatusRequiresApproval);
    o[@"approval"]=@(state==SMAppServiceStatusRequiresApproval);
    [self web:@"preferences" data:o];
}
- (void)loadPage {
    if(webReady)[self web:@"loadPage" data:@{@"center":@(showCenter),@"data":[call(@"snapshot",@[]) toDictionary]}];
}
- (void)webView:(WKWebView *)web startURLSchemeTask:(id<WKURLSchemeTask>)task {
    NSString *key=task.request.URL.path;
    if([key rangeOfString:@"^/user-[a-fA-F0-9-]+/[0-9]+$" options:NSRegularExpressionSearch].location!=NSNotFound){
        NSData *d=[NSData dataWithContentsOfFile:framePath([key substringFromIndex:1])];
        if(d){
            [task didReceiveResponse:[[NSURLResponse alloc] initWithURL:task.request.URL MIMEType:@"image/png" expectedContentLength:d.length textEncodingName:nil]];
            [task didReceiveData:d];[task didFinish];return;
        }
    }
    [task didFailWithError:[NSError errorWithDomain:NSURLErrorDomain code:NSURLErrorFileDoesNotExist userInfo:nil]];
}
- (void)webView:(WKWebView *)web stopURLSchemeTask:(id<WKURLSchemeTask>)task {}
- (void)handle:(NSDictionary *)msg {
    NSString *cmd=msg[@"cmd"];id v=msg[@"value"];
    if([cmd isEqual:@"ready"]){webReady=YES;[self updateCenter];[self loadPage];return;}
    if([cmd isEqual:@"control"]){[self control:msg[@"key"] value:v];return;}
    if([cmd isEqual:@"play"]){
        if(!duoOn)[self toggleDuo:nil];
        BOOL ok=[call(@"request",@[v]) toBool];
        [self web:@"notice" data:ok?@"已在桌面播放":@"请确认角色同屏、可见且空闲，表情和关联已启用"];return;
    }
    if([cmd isEqual:@"export"]){
        NSDictionary *info=[call(@"exportInfo",@[v]) toDictionary];
        if(![v count])return;
        BOOL zip=[msg[@"zip"] boolValue];
        NSSavePanel *panel=NSSavePanel.savePanel;
        panel.nameFieldStringValue=zip?@"一二和布布表情.zip":[info[@"clips"][0][@"original"] lastPathComponent];
        if([panel runModal]!=NSModalResponseOK)return;
        NSData *json=[NSJSONSerialization dataWithJSONObject:info options:0 error:NULL];
        [self web:@"notice" data:@"正在校验原文件并导出…"];
        NSURL *target=panel.URL;
        dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED,0),^{
            BOOL ok=exportClips([NSJSONSerialization JSONObjectWithData:json options:NSJSONReadingMutableContainers error:NULL],target,zip);
            dispatch_async(dispatch_get_main_queue(),^{[self web:@"notice" data:ok?@"已导出":@"导出失败，请检查原文件校验值和保存位置"];});
        });return;
    }
    if([cmd isEqual:@"upload"]){
        NSOpenPanel *panel=NSOpenPanel.openPanel;panel.allowedContentTypes=@[UTTypeGIF,UTTypePNG];
        if([panel runModal]!=NSModalResponseOK)return;
        NSDictionary *clip=importClip(panel.URL);
        if(!clip){[self web:@"notice" data:@"导入失败，请检查格式、文件大小、帧数和分辨率"];return;}
        NSMutableDictionary *record=[v mutableCopy];[record addEntriesFromDictionary:clip];v=record;
    }else if(![cmd isEqual:@"clip"]&&![cmd isEqual:@"rule"])return;
    if([call(@"updateLibrary",@[cmd,v]) toBool]){
        [prefs setObject:[call(@"savedLibrary",@[]) toDictionary] forKey:@"library"];
        showCenter=NO;[self loadPage];[self web:@"notice" data:@"已保存"];
    }else [self web:@"notice" data:@"请检查名称、角色、触发方和播放时长"];
}

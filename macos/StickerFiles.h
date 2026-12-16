#import <ImageIO/ImageIO.h>
#import <CommonCrypto/CommonDigest.h>

static NSString *users;
static NSString *digest(NSData *bytes) {
    unsigned char hash[CC_SHA256_DIGEST_LENGTH];
    CC_SHA256(bytes.bytes,(CC_LONG)bytes.length,hash);
    NSMutableString *s=[NSMutableString string];
    for(int i=0;i<CC_SHA256_DIGEST_LENGTH;i++)[s appendFormat:@"%02x",hash[i]];
    return s;
}
static NSString *framePath(NSString *key) {
    NSString *base=[key hasPrefix:@"user-"]?users:path(@"frames");
    return [[base stringByAppendingPathComponent:key] stringByAppendingPathExtension:@"png"];
}
static NSDictionary *importClip(NSURL *url) {
    NSFileManager *fm=NSFileManager.defaultManager;
    if([fm attributesOfItemAtPath:url.path error:NULL].fileSize>50*1024*1024)return nil;
    NSData *bytes=[NSData dataWithContentsOfURL:url];
    if(!bytes.length||bytes.length>50*1024*1024)return nil;
    CGImageSourceRef source=CGImageSourceCreateWithData((__bridge CFDataRef)bytes,NULL);
    if(!source)return nil;
    NSString *type=(__bridge NSString *)CGImageSourceGetType(source);
    BOOL gif=[type isEqual:@"com.compuserve.gif"];
    size_t count=CGImageSourceGetCount(source);
    BOOL ok=(gif||[type isEqual:@"public.png"])&&count>0&&count<=500;
    NSString *uid=[@"user-" stringByAppendingString:NSUUID.UUID.UUIDString];
    NSString *dir=[users stringByAppendingPathComponent:uid];
    NSMutableArray *times=[NSMutableArray array];
    unsigned long long pixels=0;
    if(ok)ok=[fm createDirectoryAtPath:dir withIntermediateDirectories:YES attributes:nil error:NULL];
    for(size_t i=0;ok&&i<count;i++)@autoreleasepool{
        NSDictionary *props=CFBridgingRelease(CGImageSourceCopyPropertiesAtIndex(source,i,NULL));
        NSUInteger w=[props[(__bridge id)kCGImagePropertyPixelWidth] unsignedIntegerValue];
        NSUInteger h=[props[(__bridge id)kCGImagePropertyPixelHeight] unsignedIntegerValue];
        if(!w||!h||w>2048||h>2048||(pixels+=w*h)>160000000){ok=NO;break;}
        NSDictionary *info=props[(__bridge id)kCGImagePropertyGIFDictionary];
        NSNumber *delay=info[(__bridge id)kCGImagePropertyGIFUnclampedDelayTime]?:info[(__bridge id)kCGImagePropertyGIFDelayTime];
        [times addObject:@(gif?MAX(20,round((delay?delay.doubleValue:.1)*1000)):1500)];
        CGImageRef im=CGImageSourceCreateImageAtIndex(source,i,NULL);
        NSURL *file=[NSURL fileURLWithPath:[dir stringByAppendingFormat:@"/%zu.png",i]];
        CGImageDestinationRef dest=CGImageDestinationCreateWithURL((__bridge CFURLRef)file,CFSTR("public.png"),1,NULL);
        if(im&&dest){CGImageDestinationAddImage(dest,im,NULL);ok=CGImageDestinationFinalize(dest);}else ok=NO;
        if(im)CGImageRelease(im);
        if(dest)CFRelease(dest);
    }
    CFRelease(source);
    NSString *file=[uid stringByAppendingPathExtension:gif?@"gif":@"png"];
    if(!ok||![bytes writeToFile:[dir stringByAppendingPathComponent:file] atomically:YES]){
        [fm removeItemAtPath:dir error:NULL];return nil;
    }
    return @{@"id":uid,@"times":times,@"source":@"我的上传",@"original":[uid stringByAppendingPathComponent:file],@"sha256":digest(bytes)};
}
static NSData *originalBytes(NSDictionary *clip) {
    NSString *rel=clip[@"original"];
    if(!rel.length||![rel.lastPathComponent.stringByDeletingPathExtension isEqual:clip[@"id"]]||
       ![rel.stringByDeletingLastPathComponent isEqual:[clip[@"id"] hasPrefix:@"user-"]?clip[@"id"]:@"originals"])return nil;
    NSData *b=[NSData dataWithContentsOfFile:[([clip[@"id"] hasPrefix:@"user-"]?users:root) stringByAppendingPathComponent:rel]];
    return b&&[digest(b) isEqual:clip[@"sha256"]]?b:nil;
}
static BOOL exportClips(NSDictionary *manifest,NSURL *target,BOOL zip) {
    NSArray *clips=manifest[@"clips"];
    if(!zip)return [originalBytes(clips.firstObject) writeToURL:target atomically:YES];
    NSFileManager *fm=NSFileManager.defaultManager;
    NSString *dir=[NSTemporaryDirectory() stringByAppendingPathComponent:NSUUID.UUID.UUIDString];
    NSString *files=[dir stringByAppendingPathComponent:@"originals"];
    BOOL ok=[fm createDirectoryAtPath:files withIntermediateDirectories:YES attributes:nil error:NULL];
    for(NSMutableDictionary *clip in clips)@autoreleasepool{
        NSData *bytes=originalBytes(clip);
        NSString *name=[clip[@"original"] lastPathComponent];
        if(!bytes||![bytes writeToFile:[files stringByAppendingPathComponent:name] atomically:YES]){ok=NO;break;}
        clip[@"original"]=[@"originals" stringByAppendingPathComponent:name];
    }
    if(ok)ok=[[NSJSONSerialization dataWithJSONObject:manifest options:NSJSONWritingPrettyPrinted error:NULL] writeToFile:[dir stringByAppendingPathComponent:@"manifest.json"] atomically:YES]&&
        [@"originals 内为原文件。manifest.json 保存资料和包内关联。可逐张导入 GIF 或 PNG。" writeToFile:[dir stringByAppendingPathComponent:@"README.txt"] atomically:YES encoding:NSUTF8StringEncoding error:NULL];
    if(ok){
        NSString *tmp=[dir stringByAppendingString:@".zip"];
        NSTask *task=[NSTask new];task.executableURL=[NSURL fileURLWithPath:@"/usr/bin/ditto"];
        task.arguments=@[@"-c",@"-k",@"--norsrc",dir,tmp];
        ok=[task launchAndReturnError:NULL];
        if(ok){[task waitUntilExit];ok=!task.terminationStatus&&[[NSData dataWithContentsOfFile:tmp options:NSDataReadingMappedIfSafe error:NULL] writeToURL:target atomically:YES];}
        [fm removeItemAtPath:tmp error:NULL];
    }
    [fm removeItemAtPath:dir error:NULL];return ok;
}

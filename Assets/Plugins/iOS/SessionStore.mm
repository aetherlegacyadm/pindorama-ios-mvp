#import <Foundation/Foundation.h>
#import <Security/Security.h>
#include <string.h>

static NSDictionary *SessionKey() {
    return @{(__bridge id)kSecClass: (__bridge id)kSecClassGenericPassword,
             (__bridge id)kSecAttrService: NSBundle.mainBundle.bundleIdentifier,
             (__bridge id)kSecAttrAccount: @"pindorama-google"};
}

extern "C" int PindoramaRead(unsigned char *buffer, int capacity) {
    NSMutableDictionary *query = [SessionKey() mutableCopy];
    query[(__bridge id)kSecReturnData] = @YES;
    CFTypeRef value = NULL;
    if (SecItemCopyMatching((__bridge CFDictionaryRef)query, &value) != errSecSuccess) return 0;
    NSData *data = (__bridge NSData *)value;
    int length = data.length <= capacity ? (int)data.length : 0;
    if (length > 0) [data getBytes:buffer length:length];
    CFRelease(value);
    return length;
}

extern "C" int PindoramaWrite(const char *token) {
    NSDictionary *key = SessionKey();
    if (!token || !*token) return SecItemDelete((__bridge CFDictionaryRef)key);
    NSData *data = [NSData dataWithBytes:token length:strlen(token)];
    NSDictionary *attrs = @{(__bridge id)kSecValueData: data,
                            (__bridge id)kSecAttrAccessible: (__bridge id)kSecAttrAccessibleWhenUnlockedThisDeviceOnly};
    OSStatus status = SecItemUpdate((__bridge CFDictionaryRef)key, (__bridge CFDictionaryRef)attrs);
    if (status != errSecItemNotFound) return status;
    NSMutableDictionary *item = [key mutableCopy];
    [item addEntriesFromDictionary:attrs];
    return SecItemAdd((__bridge CFDictionaryRef)item, NULL);
}

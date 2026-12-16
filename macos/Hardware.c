#include "Hardware.h"
#include <CoreGraphics/CoreGraphics.h>
#include <IOKit/IOKitLib.h>
#include <dlfcn.h>
#include <math.h>
#include <unistd.h>
#include <string.h>

// The hardware queue is serial. Missing runtime services simply disable the option.
typedef int (*ReadLevel)(uint32_t, float *);
typedef int (*WriteLevel)(uint32_t, float);
typedef bool (*Adjustable)(uint32_t);
static ReadLevel readLevel;
static WriteLevel writeLevel;
static Adjustable adjustable;
static void loadServices(void) {
    static bool tried;
    if (tried) return;
    tried = true;
    void *lib = dlopen("/System/Library/PrivateFrameworks/DisplayServices.framework/DisplayServices", RTLD_LAZY);
    if (!lib) return;
    readLevel = dlsym(lib, "DisplayServicesGetBrightness");
    writeLevel = dlsym(lib, "DisplayServicesSetBrightness");
    adjustable = dlsym(lib, "DisplayServicesCanChangeBrightness");
}

static uint8_t checksum(const uint8_t *bytes, int count, uint8_t seed) {
    while (count-- > 0) seed ^= *bytes++;
    return seed;
}

// DDC/CI luminance (VCP 0x10) only. Reject errors, stale packets and partial replies.
static bool parse(const uint8_t *data, int *value, int *max) {
    if (data[0] != 0x6e || data[1] != 0x88 || data[2] != 2 || data[3] ||
        data[4] != 0x10 || checksum(data,11,0x50)) return false;
    *max = 256*data[6]+data[7];
    *value = 256*data[8]+data[9];
    return *max > 0 && *value <= *max;
}

#if defined(__arm64__)
typedef CFTypeRef (*CreateService)(CFAllocatorRef, io_service_t);
typedef int (*CopyIdentification)(CFTypeRef, CFDataRef *);
typedef int (*Transfer)(CFTypeRef,uint32_t,uint32_t,void *,uint32_t);

static bool matches(CFDataRef bytes, uint32_t display) {
    if (!bytes || CFDataGetLength(bytes) < 128) return false;
    const uint8_t *b = CFDataGetBytePtr(bytes);
    if (memcmp(b,"\0\xff\xff\xff\xff\xff\xff\0",8)) return false;
    uint8_t sum = 0;
    for (int i=0;i<128;i++) sum += b[i];
    uint32_t serial = (uint32_t)b[12] | ((uint32_t)b[13]<<8) | ((uint32_t)b[14]<<16) | ((uint32_t)b[15]<<24);
    return !sum && (b[8]*256u+b[9]) == CGDisplayVendorNumber(display) &&
        (b[11]*256u+b[10]) == CGDisplayModelNumber(display) &&
        (!serial || !CGDisplaySerialNumber(display) || serial == CGDisplaySerialNumber(display));
}

static CFTypeRef serviceFor(uint32_t display) {
    CreateService openAV = dlsym(RTLD_DEFAULT,"IOAVServiceCreateWithService");
    CopyIdentification edid = dlsym(RTLD_DEFAULT,"IOAVServiceCopyEDID");
    if (!openAV || !edid) return NULL;
    uint32_t online[64],count=0;
    if (CGGetOnlineDisplayList(64,online,&count) || count==64) return NULL;
    for (uint32_t i=0;i<count;i++) {
        uint32_t other=online[i];
        if (other != display && CGDisplayVendorNumber(other)==CGDisplayVendorNumber(display) &&
            CGDisplayModelNumber(other)==CGDisplayModelNumber(display) &&
            (!CGDisplaySerialNumber(display) || CGDisplaySerialNumber(other)==CGDisplaySerialNumber(display))) return NULL;
    }
    io_iterator_t iter=0;
    if (IOServiceGetMatchingServices(kIOMainPortDefault,IOServiceMatching("DCPAVServiceProxy"),&iter)) return NULL;
    CFTypeRef selected=NULL;
    io_service_t object;
    while ((object=IOIteratorNext(iter))) {
        CFTypeRef location=IORegistryEntryCreateCFProperty(object, CFSTR("Location"), NULL, 0);
        CFTypeRef candidate=location && CFEqual(location,CFSTR("External")) ? openAV(NULL, object):NULL;
        if (location) CFRelease(location);
        IOObjectRelease(object);
        if (!candidate) continue;
        CFDataRef data=NULL;
        bool matched=!edid(candidate,&data) && matches(data,display);
        if (data) CFRelease(data);
        if (!matched) { CFRelease(candidate); continue; }
        if (selected) { CFRelease(candidate); CFRelease(selected); selected=NULL; break; }
        selected=candidate;
    }
    IOObjectRelease(iter);
    return selected;
}

static int exchange(uint32_t display, int route, uint8_t *packet, int length, int *value, int *max) {
    Transfer send=dlsym(RTLD_DEFAULT,"IOAVServiceWriteI2C");
    Transfer receive=dlsym(RTLD_DEFAULT,"IOAVServiceReadI2C");
    if (!send || !receive || (route && route!=2)) return 0;
    CFTypeRef service=serviceFor(display);
    if (!service) return 0;
    bool ok=!send(service,0x37,0x51,packet+1,length-1);
    if (ok && value) {
        uint8_t reply[11]={0};
        usleep(55000);
        ok=!receive(service,0x37,0x51,reply,11) && parse(reply,value,max);
    }
    CFRelease(service);
    return ok ? 2:0;
}
#else
#include <IOKit/graphics/IOGraphicsLib.h>
#include <IOKit/i2c/IOI2CInterface.h>

static int exchange(uint32_t display, int route, uint8_t *packet, int length, int *value, int *max) {
    // Intel framebuffers expose dedicated I2C buses. Reuse only the bus that answered the read.
    typedef io_service_t (*FrameBuffer)(CGDirectDisplayID);
    FrameBuffer resolve=dlsym(RTLD_DEFAULT,"CGDisplayIOServicePort");
    io_service_t fb=resolve ? resolve(display):0;
    IOItemCount count=0;
    if (!fb || IOFBGetI2CInterfaceCount(fb,&count) || count>32) return 0;
    for (IOOptionBits bus=0;bus<count;bus++) {
        if (route && route!=(int)bus+3) continue;
        io_service_t service=0;
        if (IOFBCopyI2CInterfaceForBus(fb,bus,&service)) continue;
        IOI2CConnectRef connection=NULL;
        IOReturn status=IOI2CInterfaceOpen(service,0,&connection);
        IOObjectRelease(service);
        if (status || !connection) continue;
        IOI2CRequest req={0};
        req.sendTransactionType=kIOI2CSimpleTransactionType;
        req.sendAddress=0x6e;
        req.sendBuffer=(vm_address_t)packet;
        req.sendBytes=length;
        bool ok=!IOI2CSendRequest(connection,0,&req) && !req.result;
        if (ok && value) {
            uint8_t reply[11]={0};
            usleep(55000);
            IOI2CRequest response={0};
            response.replyTransactionType=kIOI2CDDCciReplyTransactionType;
            response.replyAddress=0x6f;
            response.replyBuffer=(vm_address_t)reply;
            response.replyBytes=11;
            ok=!IOI2CSendRequest(connection,0,&response) && !response.result && parse(reply,value,max);
        }
        IOI2CInterfaceClose(connection,0);
        if (ok) return (int)bus+3;
    }
    return 0;
}
#endif

int SBRead(uint32_t id, int *value, int *max) {
    if (!CGDisplayIsOnline(id) || CGDisplayIsInMirrorSet(id)) return 0;
    loadServices();
    if (CGDisplayIsBuiltin(id) || (adjustable && adjustable(id))) {
        float level=0;
        if (!readLevel || !writeLevel || readLevel(id,&level) || !isfinite(level) || level<0 || level>1) return 0;
        *value=(int)lroundf(10000*level);
        *max=10000;
        return 1;
    }
    uint8_t request[]={0x51,0x82,1,0x10,0};
    request[4]=checksum(request,4,0x6e);
    return exchange(id,0,request,5,value,max);
}

int SBSet(uint32_t id, int route, int value) {
    if (!CGDisplayIsOnline(id) || CGDisplayIsInMirrorSet(id) || value<0 || value>65535) return 0;
    if (route==1) return writeLevel && value<=10000 && !writeLevel(id,value/10000.0f);
    if (route<2 || CGDisplayIsBuiltin(id)) return 0;
    uint8_t packet[]={0x51,0x84,3,0x10,(uint8_t)(value>>8),(uint8_t)value,0};
    packet[6]=checksum(packet,6,0x6e);
    return exchange(id,route,packet,7,NULL,NULL)!=0;
}

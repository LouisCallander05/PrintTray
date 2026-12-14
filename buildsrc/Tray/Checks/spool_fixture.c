/* Linux x64 test fixture ONLY; never packaged. Strings use 16-bit Windows wchar. */
#include <errno.h>
#include <stdint.h>
#include <string.h>
#include <uchar.h>
static int mode, installed, adds;
void FixtureMode(int m){mode=m; installed=adds=0;}
int FixtureAdds(void){return adds;}
static int sized(void *p,unsigned cb,unsigned *need,unsigned *count){*need=512;*count=0;if(!p||cb<512){errno=122;return 0;}memset(p,0,512);*count=1;return 1;}
static char16_t *text(void *p,int offset,const char16_t *v){char16_t *at=(char16_t*)((char*)p+offset), *t=at;while((*t++=*v++)!=0){}return at;}
int EnumPrintersW(unsigned flags,const char16_t *name,unsigned level,void *p,unsigned cb,unsigned *need,unsigned *count){
 if(flags==4 && !name && level==4){if(!installed){*need=*count=0;return 1;}if(!sized(p,cb,need,count))return 0; ((void**)p)[0]=text(p,256,u"\\\\print\\Library");return 1;}
 if(flags==42 && name && level==2){if(mode==3){errno=1722;return 0;}if(!sized(p,cb,need,count))return 0; ((void**)p)[2]=text(p,256,mode==4?u"Other":u"Library");((void**)p)[4]=text(p,320,u"Demo Driver");return 1;}
 errno=87;return 0;}
struct drv {uint32_t model; void *a[10]; uint32_t low,high; uint64_t version; void *b[4];};
int EnumPrinterDriversW(const char16_t *server,const char16_t *env,unsigned level,void *p,unsigned cb,unsigned *need,unsigned *count){
 if(level!=6){errno=87;return 0;}if(!server && mode==1){*need=*count=0;return 1;}
 if(!sized(p,cb,need,count))return 0;
 struct drv *d=p;d->model=3;d->a[0]=text(p,256,u"Demo Driver");d->a[1]=text(p,320,env);d->low=42;d->version=!server&&mode==2?2:1;return 1;}
int AddPrinterConnectionW(const char16_t *q){(void)q;adds++;installed=1;return 1;}
int DeletePrinterConnectionW(const char16_t *q){(void)q;installed=0;return 1;}

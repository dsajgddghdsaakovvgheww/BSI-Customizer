// Developed by Floatz4ever
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <GL/gl.h>
#include <string>
#include <cstdio>
#include <cstdarg>
#include <cstring>
#include <cstdlib>
#include <cmath>
#include <atomic>

#define GL_EXPORT_COUNT 359
extern "C" { FARPROC g_fn[GL_EXPORT_COUNT]; }
static const char* kNames[GL_EXPORT_COUNT] = {
 "wglCopyContext","wglCreateContext","wglCreateLayerContext","wglDeleteContext","wglDescribeLayerPlane",
 "wglGetCurrentContext","wglGetCurrentDC","wglGetLayerPaletteEntries","wglGetProcAddress","wglMakeCurrent",
 "wglRealizeLayerPalette","wglSetLayerPaletteEntries","wglShareLists","wglSwapLayerBuffers",
 "wglSwapMultipleBuffers","wglUseFontBitmapsA","wglUseFontBitmapsW","wglUseFontOutlinesA",
 "wglUseFontOutlinesW","glAccum","glAlphaFunc","glAreTexturesResident","glArrayElement","glBegin",
 "glBindTexture","glBitmap","glBlendFunc","glCallList","glCallLists","glClear","glClearAccum","glClearColor",
 "glClearDepth","glClearIndex","glClearStencil","glClipPlane","glColor3b","glColor3bv","glColor3d",
 "glColor3dv","glColor3f","glColor3fv","glColor3i","glColor3iv","glColor3s","glColor3sv","glColor3ub",
 "glColor3ubv","glColor3ui","glColor3uiv","glColor3us","glColor3usv","glColor4b","glColor4bv","glColor4d",
 "glColor4dv","glColor4f","glColor4fv","glColor4i","glColor4iv","glColor4s","glColor4sv","glColor4ub",
 "glColor4ubv","glColor4ui","glColor4uiv","glColor4us","glColor4usv","glColorMask","glColorMaterial",
 "glColorPointer","glCopyPixels","glCopyTexImage1D","glCopyTexImage2D","glCopyTexSubImage1D",
 "glCopyTexSubImage2D","glCullFace","glDeleteLists","glDeleteTextures","glDepthFunc","glDepthMask",
 "glDepthRange","glDisable","glDisableClientState","glDrawArrays","glDrawBuffer","glDrawElements",
 "glDrawPixels","glEdgeFlag","glEdgeFlagPointer","glEdgeFlagv","glEnable","glEnableClientState","glEnd",
 "glEndList","glEvalCoord1d","glEvalCoord1dv","glEvalCoord1f","glEvalCoord1fv","glEvalCoord2d",
 "glEvalCoord2dv","glEvalCoord2f","glEvalCoord2fv","glEvalMesh1","glEvalMesh2","glEvalPoint1","glEvalPoint2",
 "glFeedbackBuffer","glFinish","glFlush","glFogf","glFogfv","glFogi","glFogiv","glFrontFace","glFrustum",
 "glGenLists","glGenTextures","glGetBooleanv","glGetClipPlane","glGetDoublev","glGetError","glGetFloatv",
 "glGetIntegerv","glGetLightfv","glGetLightiv","glGetMapdv","glGetMapfv","glGetMapiv","glGetMaterialfv",
 "glGetMaterialiv","glGetPixelMapfv","glGetPixelMapuiv","glGetPixelMapusv","glGetPointerv",
 "glGetPolygonStipple","glGetString","glGetTexEnvfv","glGetTexEnviv","glGetTexGendv","glGetTexGenfv",
 "glGetTexGeniv","glGetTexImage","glGetTexLevelParameterfv","glGetTexLevelParameteriv","glGetTexParameterfv",
 "glGetTexParameteriv","glHint","glIndexMask","glIndexPointer","glIndexd","glIndexdv","glIndexf","glIndexfv",
 "glIndexi","glIndexiv","glIndexs","glIndexsv","glIndexub","glIndexubv","glInitNames","glInterleavedArrays",
 "glIsEnabled","glIsList","glIsTexture","glLightModelf","glLightModelfv","glLightModeli","glLightModeliv",
 "glLightf","glLightfv","glLighti","glLightiv","glLineStipple","glLineWidth","glListBase","glLoadIdentity",
 "glLoadMatrixd","glLoadMatrixf","glLoadName","glLogicOp","glMap1d","glMap1f","glMap2d","glMap2f",
 "glMapGrid1d","glMapGrid1f","glMapGrid2d","glMapGrid2f","glMaterialf","glMaterialfv","glMateriali",
 "glMaterialiv","glMatrixMode","glMultMatrixd","glMultMatrixf","glNewList","glNormal3b","glNormal3bv",
 "glNormal3d","glNormal3dv","glNormal3f","glNormal3fv","glNormal3i","glNormal3iv","glNormal3s","glNormal3sv",
 "glNormalPointer","glOrtho","glPassThrough","glPixelMapfv","glPixelMapuiv","glPixelMapusv","glPixelStoref",
 "glPixelStorei","glPixelTransferf","glPixelTransferi","glPixelZoom","glPointSize","glPolygonMode",
 "glPolygonOffset","glPolygonStipple","glPopAttrib","glPopClientAttrib","glPopMatrix","glPopName",
 "glPrioritizeTextures","glPushAttrib","glPushClientAttrib","glPushMatrix","glPushName","glRasterPos2d",
 "glRasterPos2dv","glRasterPos2f","glRasterPos2fv","glRasterPos2i","glRasterPos2iv","glRasterPos2s",
 "glRasterPos2sv","glRasterPos3d","glRasterPos3dv","glRasterPos3f","glRasterPos3fv","glRasterPos3i",
 "glRasterPos3iv","glRasterPos3s","glRasterPos3sv","glRasterPos4d","glRasterPos4dv","glRasterPos4f",
 "glRasterPos4fv","glRasterPos4i","glRasterPos4iv","glRasterPos4s","glRasterPos4sv","glReadBuffer",
 "glReadPixels","glRectd","glRectdv","glRectf","glRectfv","glRecti","glRectiv","glRects","glRectsv",
 "glRenderMode","glRotated","glRotatef","glScaled","glScalef","glScissor","glSelectBuffer","glShadeModel",
 "glStencilFunc","glStencilMask","glStencilOp","glTexCoord1d","glTexCoord1dv","glTexCoord1f","glTexCoord1fv",
 "glTexCoord1i","glTexCoord1iv","glTexCoord1s","glTexCoord1sv","glTexCoord2d","glTexCoord2dv","glTexCoord2f",
 "glTexCoord2fv","glTexCoord2i","glTexCoord2iv","glTexCoord2s","glTexCoord2sv","glTexCoord3d","glTexCoord3dv",
 "glTexCoord3f","glTexCoord3fv","glTexCoord3i","glTexCoord3iv","glTexCoord3s","glTexCoord3sv","glTexCoord4d",
 "glTexCoord4dv","glTexCoord4f","glTexCoord4fv","glTexCoord4i","glTexCoord4iv","glTexCoord4s","glTexCoord4sv",
 "glTexCoordPointer","glTexEnvf","glTexEnvfv","glTexEnvi","glTexEnviv","glTexGend","glTexGendv","glTexGenf",
 "glTexGenfv","glTexGeni","glTexGeniv","glTexImage1D","glTexImage2D","glTexParameterf","glTexParameterfv",
 "glTexParameteri","glTexParameteriv","glTexSubImage1D","glTexSubImage2D","glTranslated","glTranslatef",
 "glVertex2d","glVertex2dv","glVertex2f","glVertex2fv","glVertex2i","glVertex2iv","glVertex2s","glVertex2sv",
 "glVertex3d","glVertex3dv","glVertex3f","glVertex3fv","glVertex3i","glVertex3iv","glVertex3s","glVertex3sv",
 "glVertex4d","glVertex4dv","glVertex4f","glVertex4fv","glVertex4i","glVertex4iv","glVertex4s","glVertex4sv",
 "glVertexPointer","glViewport",
 "wglChoosePixelFormat","wglSetPixelFormat","wglGetPixelFormat","wglDescribePixelFormat",
};
#define STUB(n,i) asm(".text\n.globl " #n "_stub\n" #n "_stub:\n jmp *g_fn+" #i "*8(%rip)\n");
 STUB(wglCopyContext,0) STUB(wglCreateContext,1) STUB(wglCreateLayerContext,2) STUB(wglDeleteContext,3)
 STUB(wglDescribeLayerPlane,4) STUB(wglGetCurrentContext,5) STUB(wglGetCurrentDC,6)
 STUB(wglGetLayerPaletteEntries,7) STUB(wglGetProcAddress,8) STUB(wglMakeCurrent,9)
 STUB(wglRealizeLayerPalette,10) STUB(wglSetLayerPaletteEntries,11) STUB(wglShareLists,12)
 STUB(wglSwapLayerBuffers,13) STUB(wglSwapMultipleBuffers,14) STUB(wglUseFontBitmapsA,15)
 STUB(wglUseFontBitmapsW,16) STUB(wglUseFontOutlinesA,17) STUB(wglUseFontOutlinesW,18) STUB(glAccum,19)
 STUB(glAlphaFunc,20) STUB(glAreTexturesResident,21) STUB(glArrayElement,22) STUB(glBegin,23)
 STUB(glBindTexture,24) STUB(glBitmap,25) STUB(glBlendFunc,26) STUB(glCallList,27) STUB(glCallLists,28)
 STUB(glClear,29) STUB(glClearAccum,30) STUB(glClearColor,31) STUB(glClearDepth,32) STUB(glClearIndex,33)
 STUB(glClearStencil,34) STUB(glClipPlane,35) STUB(glColor3b,36) STUB(glColor3bv,37) STUB(glColor3d,38)
 STUB(glColor3dv,39) STUB(glColor3f,40) STUB(glColor3fv,41) STUB(glColor3i,42) STUB(glColor3iv,43)
 STUB(glColor3s,44) STUB(glColor3sv,45) STUB(glColor3ub,46) STUB(glColor3ubv,47) STUB(glColor3ui,48)
 STUB(glColor3uiv,49) STUB(glColor3us,50) STUB(glColor3usv,51) STUB(glColor4b,52) STUB(glColor4bv,53)
 STUB(glColor4d,54) STUB(glColor4dv,55) STUB(glColor4f,56) STUB(glColor4fv,57) STUB(glColor4i,58)
 STUB(glColor4iv,59) STUB(glColor4s,60) STUB(glColor4sv,61) STUB(glColor4ub,62) STUB(glColor4ubv,63)
 STUB(glColor4ui,64) STUB(glColor4uiv,65) STUB(glColor4us,66) STUB(glColor4usv,67) STUB(glColorMask,68)
 STUB(glColorMaterial,69) STUB(glColorPointer,70) STUB(glCopyPixels,71) STUB(glCopyTexImage1D,72)
 STUB(glCopyTexImage2D,73) STUB(glCopyTexSubImage1D,74) STUB(glCopyTexSubImage2D,75) STUB(glCullFace,76)
 STUB(glDeleteLists,77) STUB(glDeleteTextures,78) STUB(glDepthFunc,79) STUB(glDepthMask,80)
 STUB(glDepthRange,81) STUB(glDisable,82) STUB(glDisableClientState,83) STUB(glDrawArrays,84)
 STUB(glDrawBuffer,85) STUB(glDrawElements,86) STUB(glDrawPixels,87) STUB(glEdgeFlag,88)
 STUB(glEdgeFlagPointer,89) STUB(glEdgeFlagv,90) STUB(glEnable,91) STUB(glEnableClientState,92) STUB(glEnd,93)
 STUB(glEndList,94) STUB(glEvalCoord1d,95) STUB(glEvalCoord1dv,96) STUB(glEvalCoord1f,97)
 STUB(glEvalCoord1fv,98) STUB(glEvalCoord2d,99) STUB(glEvalCoord2dv,100) STUB(glEvalCoord2f,101)
 STUB(glEvalCoord2fv,102) STUB(glEvalMesh1,103) STUB(glEvalMesh2,104) STUB(glEvalPoint1,105)
 STUB(glEvalPoint2,106) STUB(glFeedbackBuffer,107) STUB(glFinish,108) STUB(glFlush,109) STUB(glFogf,110)
 STUB(glFogfv,111) STUB(glFogi,112) STUB(glFogiv,113) STUB(glFrontFace,114) STUB(glFrustum,115)
 STUB(glGenLists,116) STUB(glGenTextures,117) STUB(glGetBooleanv,118) STUB(glGetClipPlane,119)
 STUB(glGetDoublev,120) STUB(glGetError,121) STUB(glGetFloatv,122) STUB(glGetIntegerv,123)
 STUB(glGetLightfv,124) STUB(glGetLightiv,125) STUB(glGetMapdv,126) STUB(glGetMapfv,127) STUB(glGetMapiv,128)
 STUB(glGetMaterialfv,129) STUB(glGetMaterialiv,130) STUB(glGetPixelMapfv,131) STUB(glGetPixelMapuiv,132)
 STUB(glGetPixelMapusv,133) STUB(glGetPointerv,134) STUB(glGetPolygonStipple,135) STUB(glGetString,136)
 STUB(glGetTexEnvfv,137) STUB(glGetTexEnviv,138) STUB(glGetTexGendv,139) STUB(glGetTexGenfv,140)
 STUB(glGetTexGeniv,141) STUB(glGetTexImage,142) STUB(glGetTexLevelParameterfv,143)
 STUB(glGetTexLevelParameteriv,144) STUB(glGetTexParameterfv,145) STUB(glGetTexParameteriv,146)
 STUB(glHint,147) STUB(glIndexMask,148) STUB(glIndexPointer,149) STUB(glIndexd,150) STUB(glIndexdv,151)
 STUB(glIndexf,152) STUB(glIndexfv,153) STUB(glIndexi,154) STUB(glIndexiv,155) STUB(glIndexs,156)
 STUB(glIndexsv,157) STUB(glIndexub,158) STUB(glIndexubv,159) STUB(glInitNames,160)
 STUB(glInterleavedArrays,161) STUB(glIsEnabled,162) STUB(glIsList,163) STUB(glIsTexture,164)
 STUB(glLightModelf,165) STUB(glLightModelfv,166) STUB(glLightModeli,167) STUB(glLightModeliv,168)
 STUB(glLightf,169) STUB(glLightfv,170) STUB(glLighti,171) STUB(glLightiv,172) STUB(glLineStipple,173)
 STUB(glLineWidth,174) STUB(glListBase,175) STUB(glLoadIdentity,176) STUB(glLoadMatrixd,177)
 STUB(glLoadMatrixf,178) STUB(glLoadName,179) STUB(glLogicOp,180) STUB(glMap1d,181) STUB(glMap1f,182)
 STUB(glMap2d,183) STUB(glMap2f,184) STUB(glMapGrid1d,185) STUB(glMapGrid1f,186) STUB(glMapGrid2d,187)
 STUB(glMapGrid2f,188) STUB(glMaterialf,189) STUB(glMaterialfv,190) STUB(glMateriali,191)
 STUB(glMaterialiv,192) STUB(glMatrixMode,193) STUB(glMultMatrixd,194) STUB(glMultMatrixf,195)
 STUB(glNewList,196) STUB(glNormal3b,197) STUB(glNormal3bv,198) STUB(glNormal3d,199) STUB(glNormal3dv,200)
 STUB(glNormal3f,201) STUB(glNormal3fv,202) STUB(glNormal3i,203) STUB(glNormal3iv,204) STUB(glNormal3s,205)
 STUB(glNormal3sv,206) STUB(glNormalPointer,207) STUB(glOrtho,208) STUB(glPassThrough,209)
 STUB(glPixelMapfv,210) STUB(glPixelMapuiv,211) STUB(glPixelMapusv,212) STUB(glPixelStoref,213)
 STUB(glPixelStorei,214) STUB(glPixelTransferf,215) STUB(glPixelTransferi,216) STUB(glPixelZoom,217)
 STUB(glPointSize,218) STUB(glPolygonMode,219) STUB(glPolygonOffset,220) STUB(glPolygonStipple,221)
 STUB(glPopAttrib,222) STUB(glPopClientAttrib,223) STUB(glPopMatrix,224) STUB(glPopName,225)
 STUB(glPrioritizeTextures,226) STUB(glPushAttrib,227) STUB(glPushClientAttrib,228) STUB(glPushMatrix,229)
 STUB(glPushName,230) STUB(glRasterPos2d,231) STUB(glRasterPos2dv,232) STUB(glRasterPos2f,233)
 STUB(glRasterPos2fv,234) STUB(glRasterPos2i,235) STUB(glRasterPos2iv,236) STUB(glRasterPos2s,237)
 STUB(glRasterPos2sv,238) STUB(glRasterPos3d,239) STUB(glRasterPos3dv,240) STUB(glRasterPos3f,241)
 STUB(glRasterPos3fv,242) STUB(glRasterPos3i,243) STUB(glRasterPos3iv,244) STUB(glRasterPos3s,245)
 STUB(glRasterPos3sv,246) STUB(glRasterPos4d,247) STUB(glRasterPos4dv,248) STUB(glRasterPos4f,249)
 STUB(glRasterPos4fv,250) STUB(glRasterPos4i,251) STUB(glRasterPos4iv,252) STUB(glRasterPos4s,253)
 STUB(glRasterPos4sv,254) STUB(glReadBuffer,255) STUB(glReadPixels,256) STUB(glRectd,257) STUB(glRectdv,258)
 STUB(glRectf,259) STUB(glRectfv,260) STUB(glRecti,261) STUB(glRectiv,262) STUB(glRects,263)
 STUB(glRectsv,264) STUB(glRenderMode,265) STUB(glRotated,266) STUB(glRotatef,267) STUB(glScaled,268)
 STUB(glScalef,269) STUB(glScissor,270) STUB(glSelectBuffer,271) STUB(glShadeModel,272)
 STUB(glStencilFunc,273) STUB(glStencilMask,274) STUB(glStencilOp,275) STUB(glTexCoord1d,276)
 STUB(glTexCoord1dv,277) STUB(glTexCoord1f,278) STUB(glTexCoord1fv,279) STUB(glTexCoord1i,280)
 STUB(glTexCoord1iv,281) STUB(glTexCoord1s,282) STUB(glTexCoord1sv,283) STUB(glTexCoord2d,284)
 STUB(glTexCoord2dv,285) STUB(glTexCoord2f,286) STUB(glTexCoord2fv,287) STUB(glTexCoord2i,288)
 STUB(glTexCoord2iv,289) STUB(glTexCoord2s,290) STUB(glTexCoord2sv,291) STUB(glTexCoord3d,292)
 STUB(glTexCoord3dv,293) STUB(glTexCoord3f,294) STUB(glTexCoord3fv,295) STUB(glTexCoord3i,296)
 STUB(glTexCoord3iv,297) STUB(glTexCoord3s,298) STUB(glTexCoord3sv,299) STUB(glTexCoord4d,300)
 STUB(glTexCoord4dv,301) STUB(glTexCoord4f,302) STUB(glTexCoord4fv,303) STUB(glTexCoord4i,304)
 STUB(glTexCoord4iv,305) STUB(glTexCoord4s,306) STUB(glTexCoord4sv,307) STUB(glTexCoordPointer,308)
 STUB(glTexEnvf,309) STUB(glTexEnvfv,310) STUB(glTexEnvi,311) STUB(glTexEnviv,312) STUB(glTexGend,313)
 STUB(glTexGendv,314) STUB(glTexGenf,315) STUB(glTexGenfv,316) STUB(glTexGeni,317) STUB(glTexGeniv,318)
 STUB(glTexImage1D,319) STUB(glTexImage2D,320) STUB(glTexParameterf,321) STUB(glTexParameterfv,322)
 STUB(glTexParameteri,323) STUB(glTexParameteriv,324) STUB(glTexSubImage1D,325) STUB(glTexSubImage2D,326)
 STUB(glTranslated,327) STUB(glTranslatef,328) STUB(glVertex2d,329) STUB(glVertex2dv,330) STUB(glVertex2f,331)
 STUB(glVertex2fv,332) STUB(glVertex2i,333) STUB(glVertex2iv,334) STUB(glVertex2s,335) STUB(glVertex2sv,336)
 STUB(glVertex3d,337) STUB(glVertex3dv,338) STUB(glVertex3f,339) STUB(glVertex3fv,340) STUB(glVertex3i,341)
 STUB(glVertex3iv,342) STUB(glVertex3s,343) STUB(glVertex3sv,344) STUB(glVertex4d,345) STUB(glVertex4dv,346)
 STUB(glVertex4f,347) STUB(glVertex4fv,348) STUB(glVertex4i,349) STUB(glVertex4iv,350) STUB(glVertex4s,351)
 STUB(glVertex4sv,352) STUB(glVertexPointer,353) STUB(glViewport,354)
 STUB(wglChoosePixelFormat,355) STUB(wglSetPixelFormat,356) STUB(wglGetPixelFormat,357) STUB(wglDescribePixelFormat,358)

extern "C" {
void glBindTexture_stub();
void* __imp_glBindTexture = (void*)glBindTexture_stub;
void glDisable_stub();
void* __imp_glDisable = (void*)glDisable_stub;
void glDrawArrays_stub();
void* __imp_glDrawArrays = (void*)glDrawArrays_stub;
void glEnable_stub();
void* __imp_glEnable = (void*)glEnable_stub;
void glGetBooleanv_stub();
void* __imp_glGetBooleanv = (void*)glGetBooleanv_stub;
void glGetIntegerv_stub();
void* __imp_glGetIntegerv = (void*)glGetIntegerv_stub;
void glGetString_stub();
void* __imp_glGetString = (void*)glGetString_stub;
void glIsEnabled_stub();
void* __imp_glIsEnabled = (void*)glIsEnabled_stub;
void glTexParameteri_stub();
void* __imp_glTexParameteri = (void*)glTexParameteri_stub;
void wglGetProcAddress_stub();
void* __imp_wglGetProcAddress = (void*)wglGetProcAddress_stub;
void glTexParameterf_stub();
void* __imp_glTexParameterf = (void*)glTexParameterf_stub;
void glTexEnvf_stub();
void* __imp_glTexEnvf = (void*)glTexEnvf_stub;
void glHint_stub();
void* __imp_glHint = (void*)glHint_stub;
void glGetError_stub();
void* __imp_glGetError = (void*)glGetError_stub;
}

asm(".section .drectve,\"yn\"\n"
    ".ascii \" -export:wglCopyContext=wglCopyContext_stub\"\n"
    ".ascii \" -export:wglCreateContext=wglCreateContext_stub\"\n"
    ".ascii \" -export:wglCreateLayerContext=wglCreateLayerContext_stub\"\n"
    ".ascii \" -export:wglDeleteContext=wglDeleteContext_stub\"\n"
    ".ascii \" -export:wglDescribeLayerPlane=wglDescribeLayerPlane_stub\"\n"
    ".ascii \" -export:wglGetCurrentContext=wglGetCurrentContext_stub\"\n"
    ".ascii \" -export:wglGetCurrentDC=wglGetCurrentDC_stub\"\n"
    ".ascii \" -export:wglGetLayerPaletteEntries=wglGetLayerPaletteEntries_stub\"\n"
    ".ascii \" -export:wglGetProcAddress=wglGetProcAddress_stub\"\n"
    ".ascii \" -export:wglMakeCurrent=wglMakeCurrent_stub\"\n"
    ".ascii \" -export:wglRealizeLayerPalette=wglRealizeLayerPalette_stub\"\n"
    ".ascii \" -export:wglSetLayerPaletteEntries=wglSetLayerPaletteEntries_stub\"\n"
    ".ascii \" -export:wglShareLists=wglShareLists_stub\"\n"
    ".ascii \" -export:wglSwapLayerBuffers=wglSwapLayerBuffers_stub\"\n"
    ".ascii \" -export:wglSwapMultipleBuffers=wglSwapMultipleBuffers_stub\"\n"
    ".ascii \" -export:wglUseFontBitmapsA=wglUseFontBitmapsA_stub\"\n"
    ".ascii \" -export:wglUseFontBitmapsW=wglUseFontBitmapsW_stub\"\n"
    ".ascii \" -export:wglUseFontOutlinesA=wglUseFontOutlinesA_stub\"\n"
    ".ascii \" -export:wglUseFontOutlinesW=wglUseFontOutlinesW_stub\"\n"
    ".ascii \" -export:glAccum=glAccum_stub\"\n"
    ".ascii \" -export:glAlphaFunc=glAlphaFunc_stub\"\n"
    ".ascii \" -export:glAreTexturesResident=glAreTexturesResident_stub\"\n"
    ".ascii \" -export:glArrayElement=glArrayElement_stub\"\n"
    ".ascii \" -export:glBegin=glBegin_stub\"\n"
    ".ascii \" -export:glBindTexture=glBindTexture_stub\"\n"
    ".ascii \" -export:glBitmap=glBitmap_stub\"\n"
    ".ascii \" -export:glBlendFunc=glBlendFunc_stub\"\n"
    ".ascii \" -export:glCallList=glCallList_stub\"\n"
    ".ascii \" -export:glCallLists=glCallLists_stub\"\n"
    ".ascii \" -export:glClear=glClear_stub\"\n"
    ".ascii \" -export:glClearAccum=glClearAccum_stub\"\n"
    ".ascii \" -export:glClearColor=glClearColor_stub\"\n"
    ".ascii \" -export:glClearDepth=glClearDepth_stub\"\n"
    ".ascii \" -export:glClearIndex=glClearIndex_stub\"\n"
    ".ascii \" -export:glClearStencil=glClearStencil_stub\"\n"
    ".ascii \" -export:glClipPlane=glClipPlane_stub\"\n"
    ".ascii \" -export:glColor3b=glColor3b_stub\"\n"
    ".ascii \" -export:glColor3bv=glColor3bv_stub\"\n"
    ".ascii \" -export:glColor3d=glColor3d_stub\"\n"
    ".ascii \" -export:glColor3dv=glColor3dv_stub\"\n"
    ".ascii \" -export:glColor3f=glColor3f_stub\"\n"
    ".ascii \" -export:glColor3fv=glColor3fv_stub\"\n"
    ".ascii \" -export:glColor3i=glColor3i_stub\"\n"
    ".ascii \" -export:glColor3iv=glColor3iv_stub\"\n"
    ".ascii \" -export:glColor3s=glColor3s_stub\"\n"
    ".ascii \" -export:glColor3sv=glColor3sv_stub\"\n"
    ".ascii \" -export:glColor3ub=glColor3ub_stub\"\n"
    ".ascii \" -export:glColor3ubv=glColor3ubv_stub\"\n"
    ".ascii \" -export:glColor3ui=glColor3ui_stub\"\n"
    ".ascii \" -export:glColor3uiv=glColor3uiv_stub\"\n"
    ".ascii \" -export:glColor3us=glColor3us_stub\"\n"
    ".ascii \" -export:glColor3usv=glColor3usv_stub\"\n"
    ".ascii \" -export:glColor4b=glColor4b_stub\"\n"
    ".ascii \" -export:glColor4bv=glColor4bv_stub\"\n"
    ".ascii \" -export:glColor4d=glColor4d_stub\"\n"
    ".ascii \" -export:glColor4dv=glColor4dv_stub\"\n"
    ".ascii \" -export:glColor4f=glColor4f_stub\"\n"
    ".ascii \" -export:glColor4fv=glColor4fv_stub\"\n"
    ".ascii \" -export:glColor4i=glColor4i_stub\"\n"
    ".ascii \" -export:glColor4iv=glColor4iv_stub\"\n"
    ".ascii \" -export:glColor4s=glColor4s_stub\"\n"
    ".ascii \" -export:glColor4sv=glColor4sv_stub\"\n"
    ".ascii \" -export:glColor4ub=glColor4ub_stub\"\n"
    ".ascii \" -export:glColor4ubv=glColor4ubv_stub\"\n"
    ".ascii \" -export:glColor4ui=glColor4ui_stub\"\n"
    ".ascii \" -export:glColor4uiv=glColor4uiv_stub\"\n"
    ".ascii \" -export:glColor4us=glColor4us_stub\"\n"
    ".ascii \" -export:glColor4usv=glColor4usv_stub\"\n"
    ".ascii \" -export:glColorMask=glColorMask_stub\"\n"
    ".ascii \" -export:glColorMaterial=glColorMaterial_stub\"\n"
    ".ascii \" -export:glColorPointer=glColorPointer_stub\"\n"
    ".ascii \" -export:glCopyPixels=glCopyPixels_stub\"\n"
    ".ascii \" -export:glCopyTexImage1D=glCopyTexImage1D_stub\"\n"
    ".ascii \" -export:glCopyTexImage2D=glCopyTexImage2D_stub\"\n"
    ".ascii \" -export:glCopyTexSubImage1D=glCopyTexSubImage1D_stub\"\n"
    ".ascii \" -export:glCopyTexSubImage2D=glCopyTexSubImage2D_stub\"\n"
    ".ascii \" -export:glCullFace=glCullFace_stub\"\n"
    ".ascii \" -export:glDeleteLists=glDeleteLists_stub\"\n"
    ".ascii \" -export:glDeleteTextures=glDeleteTextures_stub\"\n"
    ".ascii \" -export:glDepthFunc=glDepthFunc_stub\"\n"
    ".ascii \" -export:glDepthMask=glDepthMask_stub\"\n"
    ".ascii \" -export:glDepthRange=glDepthRange_stub\"\n"
    ".ascii \" -export:glDisable=glDisable_stub\"\n"
    ".ascii \" -export:glDisableClientState=glDisableClientState_stub\"\n"
    ".ascii \" -export:glDrawArrays=glDrawArrays_stub\"\n"
    ".ascii \" -export:glDrawBuffer=glDrawBuffer_stub\"\n"
    ".ascii \" -export:glDrawElements=glDrawElements_stub\"\n"
    ".ascii \" -export:glDrawPixels=glDrawPixels_stub\"\n"
    ".ascii \" -export:glEdgeFlag=glEdgeFlag_stub\"\n"
    ".ascii \" -export:glEdgeFlagPointer=glEdgeFlagPointer_stub\"\n"
    ".ascii \" -export:glEdgeFlagv=glEdgeFlagv_stub\"\n"
    ".ascii \" -export:glEnable=glEnable_stub\"\n"
    ".ascii \" -export:glEnableClientState=glEnableClientState_stub\"\n"
    ".ascii \" -export:glEnd=glEnd_stub\"\n"
    ".ascii \" -export:glEndList=glEndList_stub\"\n"
    ".ascii \" -export:glEvalCoord1d=glEvalCoord1d_stub\"\n"
    ".ascii \" -export:glEvalCoord1dv=glEvalCoord1dv_stub\"\n"
    ".ascii \" -export:glEvalCoord1f=glEvalCoord1f_stub\"\n"
    ".ascii \" -export:glEvalCoord1fv=glEvalCoord1fv_stub\"\n"
    ".ascii \" -export:glEvalCoord2d=glEvalCoord2d_stub\"\n"
    ".ascii \" -export:glEvalCoord2dv=glEvalCoord2dv_stub\"\n"
    ".ascii \" -export:glEvalCoord2f=glEvalCoord2f_stub\"\n"
    ".ascii \" -export:glEvalCoord2fv=glEvalCoord2fv_stub\"\n"
    ".ascii \" -export:glEvalMesh1=glEvalMesh1_stub\"\n"
    ".ascii \" -export:glEvalMesh2=glEvalMesh2_stub\"\n"
    ".ascii \" -export:glEvalPoint1=glEvalPoint1_stub\"\n"
    ".ascii \" -export:glEvalPoint2=glEvalPoint2_stub\"\n"
    ".ascii \" -export:glFeedbackBuffer=glFeedbackBuffer_stub\"\n"
    ".ascii \" -export:glFinish=glFinish_stub\"\n"
    ".ascii \" -export:glFlush=glFlush_stub\"\n"
    ".ascii \" -export:glFogf=glFogf_stub\"\n"
    ".ascii \" -export:glFogfv=glFogfv_stub\"\n"
    ".ascii \" -export:glFogi=glFogi_stub\"\n"
    ".ascii \" -export:glFogiv=glFogiv_stub\"\n"
    ".ascii \" -export:glFrontFace=glFrontFace_stub\"\n"
    ".ascii \" -export:glFrustum=glFrustum_stub\"\n"
    ".ascii \" -export:glGenLists=glGenLists_stub\"\n"
    ".ascii \" -export:glGenTextures=glGenTextures_stub\"\n"
    ".ascii \" -export:glGetBooleanv=glGetBooleanv_stub\"\n"
    ".ascii \" -export:glGetClipPlane=glGetClipPlane_stub\"\n"
    ".ascii \" -export:glGetDoublev=glGetDoublev_stub\"\n"
    ".ascii \" -export:glGetError=glGetError_stub\"\n"
    ".ascii \" -export:glGetFloatv=glGetFloatv_stub\"\n"
    ".ascii \" -export:glGetIntegerv=glGetIntegerv_stub\"\n"
    ".ascii \" -export:glGetLightfv=glGetLightfv_stub\"\n"
    ".ascii \" -export:glGetLightiv=glGetLightiv_stub\"\n"
    ".ascii \" -export:glGetMapdv=glGetMapdv_stub\"\n"
    ".ascii \" -export:glGetMapfv=glGetMapfv_stub\"\n"
    ".ascii \" -export:glGetMapiv=glGetMapiv_stub\"\n"
    ".ascii \" -export:glGetMaterialfv=glGetMaterialfv_stub\"\n"
    ".ascii \" -export:glGetMaterialiv=glGetMaterialiv_stub\"\n"
    ".ascii \" -export:glGetPixelMapfv=glGetPixelMapfv_stub\"\n"
    ".ascii \" -export:glGetPixelMapuiv=glGetPixelMapuiv_stub\"\n"
    ".ascii \" -export:glGetPixelMapusv=glGetPixelMapusv_stub\"\n"
    ".ascii \" -export:glGetPointerv=glGetPointerv_stub\"\n"
    ".ascii \" -export:glGetPolygonStipple=glGetPolygonStipple_stub\"\n"
    ".ascii \" -export:glGetString=glGetString_stub\"\n"
    ".ascii \" -export:glGetTexEnvfv=glGetTexEnvfv_stub\"\n"
    ".ascii \" -export:glGetTexEnviv=glGetTexEnviv_stub\"\n"
    ".ascii \" -export:glGetTexGendv=glGetTexGendv_stub\"\n"
    ".ascii \" -export:glGetTexGenfv=glGetTexGenfv_stub\"\n"
    ".ascii \" -export:glGetTexGeniv=glGetTexGeniv_stub\"\n"
    ".ascii \" -export:glGetTexImage=glGetTexImage_stub\"\n"
    ".ascii \" -export:glGetTexLevelParameterfv=glGetTexLevelParameterfv_stub\"\n"
    ".ascii \" -export:glGetTexLevelParameteriv=glGetTexLevelParameteriv_stub\"\n"
    ".ascii \" -export:glGetTexParameterfv=glGetTexParameterfv_stub\"\n"
    ".ascii \" -export:glGetTexParameteriv=glGetTexParameteriv_stub\"\n"
    ".ascii \" -export:glHint=glHint_stub\"\n"
    ".ascii \" -export:glIndexMask=glIndexMask_stub\"\n"
    ".ascii \" -export:glIndexPointer=glIndexPointer_stub\"\n"
    ".ascii \" -export:glIndexd=glIndexd_stub\"\n"
    ".ascii \" -export:glIndexdv=glIndexdv_stub\"\n"
    ".ascii \" -export:glIndexf=glIndexf_stub\"\n"
    ".ascii \" -export:glIndexfv=glIndexfv_stub\"\n"
    ".ascii \" -export:glIndexi=glIndexi_stub\"\n"
    ".ascii \" -export:glIndexiv=glIndexiv_stub\"\n"
    ".ascii \" -export:glIndexs=glIndexs_stub\"\n"
    ".ascii \" -export:glIndexsv=glIndexsv_stub\"\n"
    ".ascii \" -export:glIndexub=glIndexub_stub\"\n"
    ".ascii \" -export:glIndexubv=glIndexubv_stub\"\n"
    ".ascii \" -export:glInitNames=glInitNames_stub\"\n"
    ".ascii \" -export:glInterleavedArrays=glInterleavedArrays_stub\"\n"
    ".ascii \" -export:glIsEnabled=glIsEnabled_stub\"\n"
    ".ascii \" -export:glIsList=glIsList_stub\"\n"
    ".ascii \" -export:glIsTexture=glIsTexture_stub\"\n"
    ".ascii \" -export:glLightModelf=glLightModelf_stub\"\n"
    ".ascii \" -export:glLightModelfv=glLightModelfv_stub\"\n"
    ".ascii \" -export:glLightModeli=glLightModeli_stub\"\n"
    ".ascii \" -export:glLightModeliv=glLightModeliv_stub\"\n"
    ".ascii \" -export:glLightf=glLightf_stub\"\n"
    ".ascii \" -export:glLightfv=glLightfv_stub\"\n"
    ".ascii \" -export:glLighti=glLighti_stub\"\n"
    ".ascii \" -export:glLightiv=glLightiv_stub\"\n"
    ".ascii \" -export:glLineStipple=glLineStipple_stub\"\n"
    ".ascii \" -export:glLineWidth=glLineWidth_stub\"\n"
    ".ascii \" -export:glListBase=glListBase_stub\"\n"
    ".ascii \" -export:glLoadIdentity=glLoadIdentity_stub\"\n"
    ".ascii \" -export:glLoadMatrixd=glLoadMatrixd_stub\"\n"
    ".ascii \" -export:glLoadMatrixf=glLoadMatrixf_stub\"\n"
    ".ascii \" -export:glLoadName=glLoadName_stub\"\n"
    ".ascii \" -export:glLogicOp=glLogicOp_stub\"\n"
    ".ascii \" -export:glMap1d=glMap1d_stub\"\n"
    ".ascii \" -export:glMap1f=glMap1f_stub\"\n"
    ".ascii \" -export:glMap2d=glMap2d_stub\"\n"
    ".ascii \" -export:glMap2f=glMap2f_stub\"\n"
    ".ascii \" -export:glMapGrid1d=glMapGrid1d_stub\"\n"
    ".ascii \" -export:glMapGrid1f=glMapGrid1f_stub\"\n"
    ".ascii \" -export:glMapGrid2d=glMapGrid2d_stub\"\n"
    ".ascii \" -export:glMapGrid2f=glMapGrid2f_stub\"\n"
    ".ascii \" -export:glMaterialf=glMaterialf_stub\"\n"
    ".ascii \" -export:glMaterialfv=glMaterialfv_stub\"\n"
    ".ascii \" -export:glMateriali=glMateriali_stub\"\n"
    ".ascii \" -export:glMaterialiv=glMaterialiv_stub\"\n"
    ".ascii \" -export:glMatrixMode=glMatrixMode_stub\"\n"
    ".ascii \" -export:glMultMatrixd=glMultMatrixd_stub\"\n"
    ".ascii \" -export:glMultMatrixf=glMultMatrixf_stub\"\n"
    ".ascii \" -export:glNewList=glNewList_stub\"\n"
    ".ascii \" -export:glNormal3b=glNormal3b_stub\"\n"
    ".ascii \" -export:glNormal3bv=glNormal3bv_stub\"\n"
    ".ascii \" -export:glNormal3d=glNormal3d_stub\"\n"
    ".ascii \" -export:glNormal3dv=glNormal3dv_stub\"\n"
    ".ascii \" -export:glNormal3f=glNormal3f_stub\"\n"
    ".ascii \" -export:glNormal3fv=glNormal3fv_stub\"\n"
    ".ascii \" -export:glNormal3i=glNormal3i_stub\"\n"
    ".ascii \" -export:glNormal3iv=glNormal3iv_stub\"\n"
    ".ascii \" -export:glNormal3s=glNormal3s_stub\"\n"
    ".ascii \" -export:glNormal3sv=glNormal3sv_stub\"\n"
    ".ascii \" -export:glNormalPointer=glNormalPointer_stub\"\n"
    ".ascii \" -export:glOrtho=glOrtho_stub\"\n"
    ".ascii \" -export:glPassThrough=glPassThrough_stub\"\n"
    ".ascii \" -export:glPixelMapfv=glPixelMapfv_stub\"\n"
    ".ascii \" -export:glPixelMapuiv=glPixelMapuiv_stub\"\n"
    ".ascii \" -export:glPixelMapusv=glPixelMapusv_stub\"\n"
    ".ascii \" -export:glPixelStoref=glPixelStoref_stub\"\n"
    ".ascii \" -export:glPixelStorei=glPixelStorei_stub\"\n"
    ".ascii \" -export:glPixelTransferf=glPixelTransferf_stub\"\n"
    ".ascii \" -export:glPixelTransferi=glPixelTransferi_stub\"\n"
    ".ascii \" -export:glPixelZoom=glPixelZoom_stub\"\n"
    ".ascii \" -export:glPointSize=glPointSize_stub\"\n"
    ".ascii \" -export:glPolygonMode=glPolygonMode_stub\"\n"
    ".ascii \" -export:glPolygonOffset=glPolygonOffset_stub\"\n"
    ".ascii \" -export:glPolygonStipple=glPolygonStipple_stub\"\n"
    ".ascii \" -export:glPopAttrib=glPopAttrib_stub\"\n"
    ".ascii \" -export:glPopClientAttrib=glPopClientAttrib_stub\"\n"
    ".ascii \" -export:glPopMatrix=glPopMatrix_stub\"\n"
    ".ascii \" -export:glPopName=glPopName_stub\"\n"
    ".ascii \" -export:glPrioritizeTextures=glPrioritizeTextures_stub\"\n"
    ".ascii \" -export:glPushAttrib=glPushAttrib_stub\"\n"
    ".ascii \" -export:glPushClientAttrib=glPushClientAttrib_stub\"\n"
    ".ascii \" -export:glPushMatrix=glPushMatrix_stub\"\n"
    ".ascii \" -export:glPushName=glPushName_stub\"\n"
    ".ascii \" -export:glRasterPos2d=glRasterPos2d_stub\"\n"
    ".ascii \" -export:glRasterPos2dv=glRasterPos2dv_stub\"\n"
    ".ascii \" -export:glRasterPos2f=glRasterPos2f_stub\"\n"
    ".ascii \" -export:glRasterPos2fv=glRasterPos2fv_stub\"\n"
    ".ascii \" -export:glRasterPos2i=glRasterPos2i_stub\"\n"
    ".ascii \" -export:glRasterPos2iv=glRasterPos2iv_stub\"\n"
    ".ascii \" -export:glRasterPos2s=glRasterPos2s_stub\"\n"
    ".ascii \" -export:glRasterPos2sv=glRasterPos2sv_stub\"\n"
    ".ascii \" -export:glRasterPos3d=glRasterPos3d_stub\"\n"
    ".ascii \" -export:glRasterPos3dv=glRasterPos3dv_stub\"\n"
    ".ascii \" -export:glRasterPos3f=glRasterPos3f_stub\"\n"
    ".ascii \" -export:glRasterPos3fv=glRasterPos3fv_stub\"\n"
    ".ascii \" -export:glRasterPos3i=glRasterPos3i_stub\"\n"
    ".ascii \" -export:glRasterPos3iv=glRasterPos3iv_stub\"\n"
    ".ascii \" -export:glRasterPos3s=glRasterPos3s_stub\"\n"
    ".ascii \" -export:glRasterPos3sv=glRasterPos3sv_stub\"\n"
    ".ascii \" -export:glRasterPos4d=glRasterPos4d_stub\"\n"
    ".ascii \" -export:glRasterPos4dv=glRasterPos4dv_stub\"\n"
    ".ascii \" -export:glRasterPos4f=glRasterPos4f_stub\"\n"
    ".ascii \" -export:glRasterPos4fv=glRasterPos4fv_stub\"\n"
    ".ascii \" -export:glRasterPos4i=glRasterPos4i_stub\"\n"
    ".ascii \" -export:glRasterPos4iv=glRasterPos4iv_stub\"\n"
    ".ascii \" -export:glRasterPos4s=glRasterPos4s_stub\"\n"
    ".ascii \" -export:glRasterPos4sv=glRasterPos4sv_stub\"\n"
    ".ascii \" -export:glReadBuffer=glReadBuffer_stub\"\n"
    ".ascii \" -export:glReadPixels=glReadPixels_stub\"\n"
    ".ascii \" -export:glRectd=glRectd_stub\"\n"
    ".ascii \" -export:glRectdv=glRectdv_stub\"\n"
    ".ascii \" -export:glRectf=glRectf_stub\"\n"
    ".ascii \" -export:glRectfv=glRectfv_stub\"\n"
    ".ascii \" -export:glRecti=glRecti_stub\"\n"
    ".ascii \" -export:glRectiv=glRectiv_stub\"\n"
    ".ascii \" -export:glRects=glRects_stub\"\n"
    ".ascii \" -export:glRectsv=glRectsv_stub\"\n"
    ".ascii \" -export:glRenderMode=glRenderMode_stub\"\n"
    ".ascii \" -export:glRotated=glRotated_stub\"\n"
    ".ascii \" -export:glRotatef=glRotatef_stub\"\n"
    ".ascii \" -export:glScaled=glScaled_stub\"\n"
    ".ascii \" -export:glScalef=glScalef_stub\"\n"
    ".ascii \" -export:glScissor=glScissor_stub\"\n"
    ".ascii \" -export:glSelectBuffer=glSelectBuffer_stub\"\n"
    ".ascii \" -export:glShadeModel=glShadeModel_stub\"\n"
    ".ascii \" -export:glStencilFunc=glStencilFunc_stub\"\n"
    ".ascii \" -export:glStencilMask=glStencilMask_stub\"\n"
    ".ascii \" -export:glStencilOp=glStencilOp_stub\"\n"
    ".ascii \" -export:glTexCoord1d=glTexCoord1d_stub\"\n"
    ".ascii \" -export:glTexCoord1dv=glTexCoord1dv_stub\"\n"
    ".ascii \" -export:glTexCoord1f=glTexCoord1f_stub\"\n"
    ".ascii \" -export:glTexCoord1fv=glTexCoord1fv_stub\"\n"
    ".ascii \" -export:glTexCoord1i=glTexCoord1i_stub\"\n"
    ".ascii \" -export:glTexCoord1iv=glTexCoord1iv_stub\"\n"
    ".ascii \" -export:glTexCoord1s=glTexCoord1s_stub\"\n"
    ".ascii \" -export:glTexCoord1sv=glTexCoord1sv_stub\"\n"
    ".ascii \" -export:glTexCoord2d=glTexCoord2d_stub\"\n"
    ".ascii \" -export:glTexCoord2dv=glTexCoord2dv_stub\"\n"
    ".ascii \" -export:glTexCoord2f=glTexCoord2f_stub\"\n"
    ".ascii \" -export:glTexCoord2fv=glTexCoord2fv_stub\"\n"
    ".ascii \" -export:glTexCoord2i=glTexCoord2i_stub\"\n"
    ".ascii \" -export:glTexCoord2iv=glTexCoord2iv_stub\"\n"
    ".ascii \" -export:glTexCoord2s=glTexCoord2s_stub\"\n"
    ".ascii \" -export:glTexCoord2sv=glTexCoord2sv_stub\"\n"
    ".ascii \" -export:glTexCoord3d=glTexCoord3d_stub\"\n"
    ".ascii \" -export:glTexCoord3dv=glTexCoord3dv_stub\"\n"
    ".ascii \" -export:glTexCoord3f=glTexCoord3f_stub\"\n"
    ".ascii \" -export:glTexCoord3fv=glTexCoord3fv_stub\"\n"
    ".ascii \" -export:glTexCoord3i=glTexCoord3i_stub\"\n"
    ".ascii \" -export:glTexCoord3iv=glTexCoord3iv_stub\"\n"
    ".ascii \" -export:glTexCoord3s=glTexCoord3s_stub\"\n"
    ".ascii \" -export:glTexCoord3sv=glTexCoord3sv_stub\"\n"
    ".ascii \" -export:glTexCoord4d=glTexCoord4d_stub\"\n"
    ".ascii \" -export:glTexCoord4dv=glTexCoord4dv_stub\"\n"
    ".ascii \" -export:glTexCoord4f=glTexCoord4f_stub\"\n"
    ".ascii \" -export:glTexCoord4fv=glTexCoord4fv_stub\"\n"
    ".ascii \" -export:glTexCoord4i=glTexCoord4i_stub\"\n"
    ".ascii \" -export:glTexCoord4iv=glTexCoord4iv_stub\"\n"
    ".ascii \" -export:glTexCoord4s=glTexCoord4s_stub\"\n"
    ".ascii \" -export:glTexCoord4sv=glTexCoord4sv_stub\"\n"
    ".ascii \" -export:glTexCoordPointer=glTexCoordPointer_stub\"\n"
    ".ascii \" -export:glTexEnvf=glTexEnvf_stub\"\n"
    ".ascii \" -export:glTexEnvfv=glTexEnvfv_stub\"\n"
    ".ascii \" -export:glTexEnvi=glTexEnvi_stub\"\n"
    ".ascii \" -export:glTexEnviv=glTexEnviv_stub\"\n"
    ".ascii \" -export:glTexGend=glTexGend_stub\"\n"
    ".ascii \" -export:glTexGendv=glTexGendv_stub\"\n"
    ".ascii \" -export:glTexGenf=glTexGenf_stub\"\n"
    ".ascii \" -export:glTexGenfv=glTexGenfv_stub\"\n"
    ".ascii \" -export:glTexGeni=glTexGeni_stub\"\n"
    ".ascii \" -export:glTexGeniv=glTexGeniv_stub\"\n"
    ".ascii \" -export:glTexImage1D=glTexImage1D_stub\"\n"
    ".ascii \" -export:glTexImage2D=glTexImage2D_stub\"\n"
    ".ascii \" -export:glTexParameterf=glTexParameterf_stub\"\n"
    ".ascii \" -export:glTexParameterfv=glTexParameterfv_stub\"\n"
    ".ascii \" -export:glTexParameteri=glTexParameteri_stub\"\n"
    ".ascii \" -export:glTexParameteriv=glTexParameteriv_stub\"\n"
    ".ascii \" -export:glTexSubImage1D=glTexSubImage1D_stub\"\n"
    ".ascii \" -export:glTexSubImage2D=glTexSubImage2D_stub\"\n"
    ".ascii \" -export:glTranslated=glTranslated_stub\"\n"
    ".ascii \" -export:glTranslatef=glTranslatef_stub\"\n"
    ".ascii \" -export:glVertex2d=glVertex2d_stub\"\n"
    ".ascii \" -export:glVertex2dv=glVertex2dv_stub\"\n"
    ".ascii \" -export:glVertex2f=glVertex2f_stub\"\n"
    ".ascii \" -export:glVertex2fv=glVertex2fv_stub\"\n"
    ".ascii \" -export:glVertex2i=glVertex2i_stub\"\n"
    ".ascii \" -export:glVertex2iv=glVertex2iv_stub\"\n"
    ".ascii \" -export:glVertex2s=glVertex2s_stub\"\n"
    ".ascii \" -export:glVertex2sv=glVertex2sv_stub\"\n"
    ".ascii \" -export:glVertex3d=glVertex3d_stub\"\n"
    ".ascii \" -export:glVertex3dv=glVertex3dv_stub\"\n"
    ".ascii \" -export:glVertex3f=glVertex3f_stub\"\n"
    ".ascii \" -export:glVertex3fv=glVertex3fv_stub\"\n"
    ".ascii \" -export:glVertex3i=glVertex3i_stub\"\n"
    ".ascii \" -export:glVertex3iv=glVertex3iv_stub\"\n"
    ".ascii \" -export:glVertex3s=glVertex3s_stub\"\n"
    ".ascii \" -export:glVertex3sv=glVertex3sv_stub\"\n"
    ".ascii \" -export:glVertex4d=glVertex4d_stub\"\n"
    ".ascii \" -export:glVertex4dv=glVertex4dv_stub\"\n"
    ".ascii \" -export:glVertex4f=glVertex4f_stub\"\n"
    ".ascii \" -export:glVertex4fv=glVertex4fv_stub\"\n"
    ".ascii \" -export:glVertex4i=glVertex4i_stub\"\n"
    ".ascii \" -export:glVertex4iv=glVertex4iv_stub\"\n"
    ".ascii \" -export:glVertex4s=glVertex4s_stub\"\n"
    ".ascii \" -export:glVertex4sv=glVertex4sv_stub\"\n"
    ".ascii \" -export:glVertexPointer=glVertexPointer_stub\"\n"
    ".ascii \" -export:glViewport=glViewport_stub\"\n"
    ".ascii \" -export:wglChoosePixelFormat=wglChoosePixelFormat_stub\"\n"
    ".ascii \" -export:wglSetPixelFormat=wglSetPixelFormat_stub\"\n"
    ".ascii \" -export:wglGetPixelFormat=wglGetPixelFormat_stub\"\n"
    ".ascii \" -export:wglDescribePixelFormat=wglDescribePixelFormat_stub\"\n"
    ".text\n");

static HMODULE g_self;
static std::wstring g_dir;
static std::wstring g_dataDir;
static std::wstring g_logFileDir;
static void InitDataDirs() {
    wchar_t buf[MAX_PATH] = {}; DWORD n = GetEnvironmentVariableW(L"LOCALAPPDATA", buf, MAX_PATH);
    std::wstring base = (n > 0 && n < MAX_PATH) ? buf : g_dir;
    if (!base.empty() && base.back() != L'\\') base += L'\\';
    g_dataDir = base + L"HD-Player\\"; CreateDirectoryW(g_dataDir.c_str(), nullptr);
    g_logFileDir = g_dataDir + L"log\\"; CreateDirectoryW(g_logFileDir.c_str(), nullptr);
}
static FILE* g_log;
static void Log(const char* fmt, ...) {
    if (!g_log) { std::wstring p = g_logFileDir + L"potato.log"; g_log = _wfopen(p.c_str(), L"w"); }
    if (!g_log) return;
    va_list a; va_start(a, fmt); vfprintf(g_log, fmt, a); va_end(a); fputc('\n', g_log); fflush(g_log);
}

struct Config { float potato = 0, potato_lod = 3.0f; } cfg;
static void SaveConfig() {
    std::wstring p = g_dataDir + L"potato.ini", tmp = p + L".tmp"; FILE* f = _wfopen(tmp.c_str(), L"w"); if (!f) return;
    fprintf(f, "potato=%.0f\npotato_lod=%.2f\n", cfg.potato, cfg.potato_lod);
    fclose(f);
    if (!MoveFileExW(tmp.c_str(), p.c_str(), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)) DeleteFileW(tmp.c_str());
}
static void LoadConfig() {
    std::wstring p = g_dataDir + L"potato.ini"; FILE* f = _wfopen(p.c_str(), L"r"); if (!f) return;
    char line[256];
    while (fgets(line, sizeof line, f)) {
        char* eq = strchr(line, '='); if (!eq) continue; *eq = 0; float v = (float)atof(eq + 1);
        if (!strcmp(line, "potato")) cfg.potato = v > 0.5f ? 1.f : 0.f;
        else if (!strcmp(line, "potato_lod")) cfg.potato_lod = fminf(fmaxf(v, 0.5f), 6.f);
    }
    fclose(f);
}

#define PT_N 65536
static std::atomic<bool>     g_potato{false};
static std::atomic<unsigned> g_gen{1};
static std::atomic<unsigned> g_texGen[PT_N], g_smpGen[PT_N];
static bool g_vendorKnown = false, g_isIntel = false;
static char g_vendorName[16] = "--";
static thread_local bool tl_pOn = false, tl_pDirty = true, tl_inSweep = false, tl_ditherWas = false;
static thread_local unsigned tl_pGen = 0;

typedef void   (APIENTRY *P_ActiveTexture)(GLenum);
typedef void   (APIENTRY *P_SamplerParameterf)(GLuint, GLenum, GLfloat);
static P_ActiveTexture p_ActiveTexture; static P_SamplerParameterf p_SamplerParameterf;

typedef void (APIENTRY *P_BindTexture)(GLenum, GLuint);
typedef void (APIENTRY *P_DrawElements)(GLenum, GLsizei, GLenum, const void*);
typedef void (APIENTRY *P_DrawArrays)(GLenum, GLint, GLsizei);
typedef void (APIENTRY *P_DrawRangeElements)(GLenum, GLuint, GLuint, GLsizei, GLenum, const void*);
typedef void (APIENTRY *P_DrawElementsInstanced)(GLenum, GLsizei, GLenum, const void*, GLsizei);
typedef void (APIENTRY *P_DrawArraysInstanced)(GLenum, GLint, GLsizei, GLsizei);
typedef void (APIENTRY *P_BindSampler)(GLuint, GLuint);
typedef void (APIENTRY *P_BindTextureUnit)(GLuint, GLuint);
typedef PROC (WINAPI *P_wglGetProcAddress)(LPCSTR);
static P_BindTexture r_BindTexture; static P_DrawElements r_DrawElements; static P_DrawArrays r_DrawArrays;
static P_DrawRangeElements r_DrawRangeElements; static P_DrawElementsInstanced r_DrawElementsInstanced;
static P_DrawArraysInstanced r_DrawArraysInstanced; static P_BindSampler r_BindSampler;
static P_BindTextureUnit r_BindTextureUnit; static P_wglGetProcAddress r_wglGetProcAddress;

static void SetPotato(bool on) {
    g_potato = on; cfg.potato = on ? 1.f : 0.f; g_gen++;
    Log("potato %s (vendor=%s, lod=%.2f)", on ? "ON" : "OFF", g_vendorName, cfg.potato_lod);
    SaveConfig();
}

static void PotatoDetect() {
    if (g_vendorKnown) return;
    const char* v = (const char*)glGetString(GL_VENDOR); const char* r = (const char*)glGetString(GL_RENDERER);
    if (!v && !r) return;
    std::string s = std::string(v ? v : "") + " | " + (r ? r : ""); for (auto& c : s) c = (char)tolower((unsigned char)c);
    std::string vs = v ? v : ""; for (auto& c : vs) c = (char)tolower((unsigned char)c);
    g_isIntel = vs.empty() ? (s.find("intel") != std::string::npos) : (vs.find("intel") != std::string::npos);
    const char* n = g_isIntel ? "Intel" : s.find("nvidia") != std::string::npos ? "NVIDIA"
                  : (s.find("amd") != std::string::npos || s.find("ati") != std::string::npos || s.find("radeon") != std::string::npos) ? "AMD" : "GPU";
    snprintf(g_vendorName, sizeof g_vendorName, "%s", n); g_vendorKnown = true;
    Log("potato: GPU detected = %s (VENDOR=%s | RENDERER=%s) -> %s path", n, v ? v : "?", r ? r : "?", g_isIntel ? "Intel" : "NVIDIA/AMD");
}

static void PotatoDrain() { for (int i = 0; i < 8 && glGetError() != 0; i++) {} }

static void PotatoState(bool on) {
    static const GLenum hints[5] = { 0x0C50, 0x0C54, 0x8192, 0x84EF, 0x8B8B };
    if (on) {
        tl_ditherWas = glIsEnabled(0x0BD0) != 0;
        glDisable(0x0BD0); glDisable(0x0B60); glDisable(0x0B41); glDisable(0x0B20); glDisable(0x0B10);
        for (GLenum h : hints) glHint(h, 0x1101);
    } else {
        if (tl_ditherWas) glEnable(0x0BD0);
        for (GLenum h : hints) glHint(h, 0x1100);
    }
    PotatoDrain();
}

static inline void PtTex(GLenum target, GLint id, bool on, float bias) {
    if (id <= 0 || id >= PT_N) return;
    unsigned gen = g_gen.load(std::memory_order_relaxed), cur = g_texGen[id].load(std::memory_order_relaxed);
    if (on) {
        if (cur == gen) return;
        glTexParameterf(target, 0x8501, bias);
        if (!g_isIntel) glTexParameterf(target, 0x813A, bias);
        g_texGen[id].store(gen, std::memory_order_relaxed);
    } else if (cur) {
        glTexParameterf(target, 0x8501, 0.f);
        if (!g_isIntel) glTexParameterf(target, 0x813A, -1000.f);
        g_texGen[id].store(0, std::memory_order_relaxed);
    }
}
static inline void PtSmp(GLint id, bool on, float bias) {
    if (id <= 0 || id >= PT_N || !p_SamplerParameterf) return;
    unsigned gen = g_gen.load(std::memory_order_relaxed), cur = g_smpGen[id].load(std::memory_order_relaxed);
    if (on) {
        if (cur == gen) return;
        p_SamplerParameterf((GLuint)id, 0x8501, bias);
        if (!g_isIntel) p_SamplerParameterf((GLuint)id, 0x813A, bias);
        g_smpGen[id].store(gen, std::memory_order_relaxed);
    } else if (cur) {
        p_SamplerParameterf((GLuint)id, 0x8501, 0.f);
        if (!g_isIntel) p_SamplerParameterf((GLuint)id, 0x813A, -1000.f);
        g_smpGen[id].store(0, std::memory_order_relaxed);
    }
}

static void PotatoSweep(bool on) {
    PotatoDetect();
    if (!p_ActiveTexture) p_ActiveTexture = (P_ActiveTexture)wglGetProcAddress("glActiveTexture");
    if (!p_SamplerParameterf) p_SamplerParameterf = (P_SamplerParameterf)wglGetProcAddress("glSamplerParameterf");
    float bias = cfg.potato_lod;
    GLint maxU = 1, activeU = 0x84C0, prog = 0;
    if (p_ActiveTexture) { glGetIntegerv(0x8B4D, &maxU); if (maxU > 8) maxU = 8; if (maxU < 1) maxU = 1; glGetIntegerv(0x84E0, &activeU); }
    glGetIntegerv(0x8B8D, &prog);
    static const GLenum tgt[3][2] = { { 0x0DE1, 0x8069 }, { 0x8513, 0x8514 }, { 0x8C1A, 0x8C1D } };
    for (int u = 0; u < maxU; u++) {
        if (p_ActiveTexture) p_ActiveTexture(0x84C0 + u);
        if (g_isIntel && !prog) glTexEnvf(0x8500, 0x8501, on ? bias : 0.f);
        for (int k = 0; k < 3; k++) { GLint id = 0; glGetIntegerv(tgt[k][1], &id); PtTex(tgt[k][0], id, on, bias); }
        if (p_SamplerParameterf) { GLint s = 0; glGetIntegerv(0x8919, &s); PtSmp(s, on, bias); }
    }
    if (p_ActiveTexture) p_ActiveTexture((GLenum)activeU);
    PotatoDrain();
}

static inline void PotatoPre() {
    if (tl_inSweep) return;
    bool want = g_potato.load(std::memory_order_relaxed);
    if (!want && !tl_pOn) return;
    tl_inSweep = true;
    if (want != tl_pOn) { PotatoDetect(); PotatoState(want); tl_pOn = want; tl_pDirty = true; }
    if (want) { unsigned g = g_gen.load(std::memory_order_relaxed); if (tl_pDirty || tl_pGen != g) { tl_pDirty = false; tl_pGen = g; PotatoSweep(true); } }
    else if (tl_pDirty) { tl_pDirty = false; PotatoSweep(false); }
    tl_inSweep = false;
}
static inline void PotatoFrame() { if (g_potato.load(std::memory_order_relaxed)) g_gen++; }

static void APIENTRY w_glBindTexture(GLenum target, GLuint tex) {
    r_BindTexture(target, tex); tl_pDirty = true;
    if (!g_potato.load(std::memory_order_relaxed) && !tl_inSweep && tex && tex < PT_N && g_texGen[tex].load(std::memory_order_relaxed)) {
        bool was = tl_inSweep; tl_inSweep = true; PtTex(target, (GLint)tex, false, 0.f); PotatoDrain(); tl_inSweep = was;
    }
}
static void APIENTRY w_glBindSampler(GLuint unit, GLuint s) {
    r_BindSampler(unit, s); tl_pDirty = true;
    if (!g_potato.load(std::memory_order_relaxed) && s && s < PT_N && g_smpGen[s].load(std::memory_order_relaxed)) PtSmp((GLint)s, false, 0.f);
}
static void APIENTRY w_glBindTextureUnit(GLuint unit, GLuint tex) { r_BindTextureUnit(unit, tex); tl_pDirty = true; }
static void APIENTRY w_glDrawElements(GLenum m, GLsizei c, GLenum t, const void* i) { PotatoPre(); r_DrawElements(m, c, t, i); }
static void APIENTRY w_glDrawArrays(GLenum m, GLint f, GLsizei c) { PotatoPre(); r_DrawArrays(m, f, c); }
static void APIENTRY w_glDrawRangeElements(GLenum m, GLuint s, GLuint e, GLsizei c, GLenum t, const void* i) { PotatoPre(); r_DrawRangeElements(m, s, e, c, t, i); }
static void APIENTRY w_glDrawElementsInstanced(GLenum m, GLsizei c, GLenum t, const void* i, GLsizei p) { PotatoPre(); r_DrawElementsInstanced(m, c, t, i, p); }
static void APIENTRY w_glDrawArraysInstanced(GLenum m, GLint f, GLsizei c, GLsizei p) { PotatoPre(); r_DrawArraysInstanced(m, f, c, p); }

static PROC WINAPI w_wglGetProcAddress(LPCSTR name) {
    PROC p = r_wglGetProcAddress ? r_wglGetProcAddress(name) : nullptr;
    if (!p || !name) return p;
#define PT_HK(n) if (!strcmp(name, "gl" #n)) { if (!r_##n) r_##n = (P_##n)p; return (PROC)w_gl##n; }
    PT_HK(DrawRangeElements) PT_HK(DrawElementsInstanced) PT_HK(DrawArraysInstanced) PT_HK(BindSampler) PT_HK(BindTextureUnit)
#undef PT_HK
    if (!strcmp(name, "glDrawElements") && r_DrawElements) return (PROC)w_glDrawElements;
    if (!strcmp(name, "glDrawArrays") && r_DrawArrays) return (PROC)w_glDrawArrays;
    if (!strcmp(name, "glBindTexture") && r_BindTexture) return (PROC)w_glBindTexture;
    return p;
}

static int PtIdx(const char* n) { for (int i = 0; i < GL_EXPORT_COUNT; i++) if (!strcmp(kNames[i], n)) return i; return -1; }
template <class F> static void PtHook(const char* n, F wrapper, F* real) {
    int i = PtIdx(n); if (i < 0 || !g_fn[i]) return;
    *real = (F)g_fn[i]; g_fn[i] = (FARPROC)wrapper;
}
static void PotatoInstallHooks() {
    PtHook("glBindTexture", w_glBindTexture, &r_BindTexture);
    PtHook("glDrawElements", w_glDrawElements, &r_DrawElements);
    PtHook("glDrawArrays", w_glDrawArrays, &r_DrawArrays);
    PtHook("wglGetProcAddress", w_wglGetProcAddress, &r_wglGetProcAddress);
}

static DWORD WINAPI HotkeyThread(LPVOID) {
    bool was = false;
    for (;;) {
        Sleep(60);
        bool key = (GetAsyncKeyState(VK_F9) & 0x8000) != 0;
        if (key && !was) SetPotato(!g_potato.load());
        was = key;
    }
}

static HMODULE g_realGl;
typedef BOOL (WINAPI *PFN_wglSwapBuffers)(HDC);
static PFN_wglSwapBuffers g_realSwapBuffers;

extern "C" __declspec(dllexport) BOOL WINAPI wglSwapBuffers(HDC dc) {
    PotatoFrame();
    if (!g_realSwapBuffers) return FALSE;
    return g_realSwapBuffers(dc);
}

static DWORD WINAPI InitThread(LPVOID) {
    LoadConfig();
    if (cfg.potato > 0.5f) SetPotato(true);
    Log("BUILD potato-only %s %s", __DATE__, __TIME__);
    CreateThread(nullptr, 0, HotkeyThread, nullptr, 0, nullptr);
    Log("potato-only init, F9 toggles potato mode");
    Log("real opengl32 handle=%p realSwapBuffers=%p", g_realGl, g_realSwapBuffers);
    return 0;
}

BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        g_self = h; DisableThreadLibraryCalls(h);
        wchar_t p[MAX_PATH]; GetModuleFileNameW(h, p, MAX_PATH); std::wstring s = p; g_dir = s.substr(0, s.find_last_of(L"\\/") + 1);
        InitDataDirs();
        wchar_t sys[MAX_PATH]; GetSystemDirectoryW(sys, MAX_PATH); std::wstring real = std::wstring(sys) + L"\\opengl32.dll";
        g_realGl = LoadLibraryW(real.c_str());
        for (int i = 0; i < GL_EXPORT_COUNT; i++) g_fn[i] = g_realGl ? GetProcAddress(g_realGl, kNames[i]) : nullptr;
        g_realSwapBuffers = g_realGl ? (PFN_wglSwapBuffers)GetProcAddress(g_realGl, "wglSwapBuffers") : nullptr;
        if (g_realGl) PotatoInstallHooks();
        wchar_t exe[MAX_PATH]; GetModuleFileNameW(nullptr, exe, MAX_PATH); std::wstring e = exe; for (auto& c : e) c = towlower(c);
        if (e.find(L"hd-player") != std::wstring::npos) CreateThread(nullptr, 0, InitThread, nullptr, 0, nullptr);
    }
    return TRUE;
}

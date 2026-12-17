#ifndef STUB_GL_H
#define STUB_GL_H
#include <stdint.h>
#include <stddef.h>
typedef unsigned int GLenum;
typedef unsigned int GLuint;
typedef int GLint;
typedef int GLsizei;
typedef float GLfloat;
typedef unsigned char GLboolean;
typedef unsigned int GLbitfield;
typedef unsigned char GLubyte;
#define GL_TEXTURE_2D 0x0DE1
#define GL_TEXTURE0   0x84C0
#define GL_TEXTURE1   0x84C1
#define GL_TEXTURE2   0x84C2
#define GL_RGB        0x1907
#define GL_RGBA       0x1908
#define GL_UNSIGNED_BYTE 0x1401
#define GL_PACK_ALIGNMENT 0x0D05
void glGetIntegerv(GLenum, GLint*);
void glPixelStorei(GLenum, GLint);
#endif

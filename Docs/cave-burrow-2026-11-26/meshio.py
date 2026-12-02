import re,struct,uuid
def read_mesh(path):
    s=open(path).read()
    vc=int(re.search(r'm_VertexCount: (\d+)',s).group(1))
    ds=int(re.search(r'm_DataSize: (\d+)',s).group(1))
    data=bytes.fromhex(re.search(r'_typelessdata: ([0-9a-f]+)',s).group(1))
    assert len(data)==ds, (len(data),ds)
    stride=ds//vc
    idxfmt=int(re.search(r'm_IndexFormat: (\d)',s).group(1))
    ib=bytes.fromhex(re.search(r'm_IndexBuffer: ([0-9a-f]+)',s).group(1))
    idx=list(struct.unpack('<%d%s'%(len(ib)//(2 if idxfmt==0 else 4),'H' if idxfmt==0 else 'I'),ib))
    V=[]
    for i in range(vc):
        f=struct.unpack_from('<%df'%(stride//4),data,i*stride)
        V.append({'p':f[0:3],'n':f[3:6],'c':f[6:10] if stride>=40 else (1,1,1,1)})
    return s,V,idx,stride
def write_mesh(template_text,name,V,idx,out_path,guid=None):
    """V: list of dict p,n,c (40-byte layout). 16-bit or 32-bit indices chosen automatically."""
    s=template_text
    vc=len(V)
    data=b''.join(struct.pack('<10f',*v['p'],*v['n'],*v['c']) for v in V)
    fmt32=vc>65535
    ib=struct.pack('<%d%s'%(len(idx),'I' if fmt32 else 'H'),*idx)
    xs=[v['p'][0] for v in V]; ys=[v['p'][1] for v in V]; zs=[v['p'][2] for v in V]
    cen=((min(xs)+max(xs))/2,(min(ys)+max(ys))/2,(min(zs)+max(zs))/2); ext=((max(xs)-min(xs))/2,(max(ys)-min(ys))/2,(max(zs)-min(zs))/2)
    aabb='m_Center: {x: %.9g, y: %.9g, z: %.9g}\n%sm_Extent: {x: %.9g, y: %.9g, z: %.9g}'
    s=re.sub(r'm_Name: .*','m_Name: '+name,s,count=1)
    s=re.sub(r'indexCount: \d+','indexCount: %d'%len(idx),s,count=1)
    s=re.sub(r'(\n    vertexCount: )\d+',r'\g<1>%d'%vc,s,count=1)
    s=re.sub(r'm_VertexCount: \d+','m_VertexCount: %d'%vc,s,count=1)
    s=re.sub(r'm_DataSize: \d+','m_DataSize: %d'%len(data),s,count=1)
    s=re.sub(r'_typelessdata: [0-9a-f]*','_typelessdata: '+data.hex(),s,count=1)
    s=re.sub(r'm_IndexFormat: \d','m_IndexFormat: %d'%(1 if fmt32 else 0),s,count=1)
    s=re.sub(r'm_IndexBuffer: [0-9a-f]*','m_IndexBuffer: '+ib.hex(),s,count=1)
    s=re.sub(r'    localAABB:\n      m_Center: \{[^}]*\}\n      m_Extent: \{[^}]*\}','    localAABB:\n      '+aabb%(cen+('      ',)+ext),s,count=1)
    s=re.sub(r'  m_LocalAABB:\n    m_Center: \{[^}]*\}\n    m_Extent: \{[^}]*\}','  m_LocalAABB:\n    '+aabb%(cen+('    ',)+ext),s,count=1)
    open(out_path,'w').write(s)
    import os
    if not os.path.exists(out_path+'.meta'):
        g=guid or uuid.uuid4().hex
        open(out_path+'.meta','w').write('fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 4300000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'%g)
    return re.search(r'guid: (\w+)',open(out_path+'.meta').read()).group(1)
